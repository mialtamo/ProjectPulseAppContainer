using Azure;
using Azure.Data.Tables;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.ApplicationInsights;
using Microsoft.Extensions.Options;
using ProjectPulse.Processor.Options;

namespace ProjectPulse.Processor.Services;

public sealed record DocmpProbeBody(string? Text, bool Truncated, bool Redacted)
{
    // Each body is stored in its own Azure Table string property (64 KiB UTF-16 limit).
    public const int MaxChars = 16000;
    public static DocmpProbeBody Capture(string body, IEnumerable<string?> secrets)
    {
        var original = body;
        foreach (var secret in secrets.Where(s => !string.IsNullOrEmpty(s)).Distinct())
            body = body.Replace(secret!, "[REDACTED]", StringComparison.Ordinal);
        var redacted = !string.Equals(body, original, StringComparison.Ordinal);
        var truncated = body.Length > MaxChars;
        if (truncated)
        {
            var length = char.IsHighSurrogate(body[MaxChars - 1]) ? MaxChars - 1 : MaxChars;
            body = body[..length];
        }
        return new(body, truncated, redacted);
    }
}

public sealed record DocmpProbeAttempt(
    string CorrelationId, DateTimeOffset StartedUtc, DateTimeOffset CompletedUtc,
    string? Endpoint, bool PostAttempted, string ExpectedErrorCode, int ExpectedStatus,
    DocmpProbeResult? Result, string Reason, int? TransportStatus, string? ErrorType,
    bool RequestTruncated, bool ResponseTruncated, bool RequestRedacted, bool ResponseRedacted, int? GatewayStatus = null)
{
    public bool Healthy => Result?.Healthy == true;
}

public sealed record DocmpProbeCapture(DocmpProbeAttempt Attempt, string? RequestBody, string? ResponseBody);
public sealed record DocmpProbeHistoryItem(string Id, string IncidentId, string Role, bool SharedStateUpdated, DocmpProbeAttempt Attempt);
public sealed record DocmpProbeHistoryDetail(DocmpProbeHistoryItem Item, string? RequestBody, string? ResponseBody);

/// <summary>Operational history, isolated from all claim partitions, counters, cleanup and writebacks.</summary>
public sealed class DocmpProbeHistoryStore
{
    public const int HistoryLimit = 50;
    private readonly TableClient _table;
    private readonly string _partition;
    private readonly ILogger<DocmpProbeHistoryStore> _logger;
    private readonly TelemetryClient? _telemetry;

    public DocmpProbeHistoryStore(IOptions<ClaimProcessorOptions> options, ILogger<DocmpProbeHistoryStore> logger,
        TelemetryClient? telemetry = null)
    {
        var settings = options.Value;
        var connection = Environment.GetEnvironmentVariable("RequestHistoryStorageConnectionString")
            ?? Environment.GetEnvironmentVariable("AzureWebJobsStorage")
            ?? throw new InvalidOperationException("DOCMP probe history requires request history storage.");
        _table = new TableClient(connection, settings.RequestHistoryTableName);
        _partition = "!docmp-probes-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            (settings.ServiceBusFullyQualifiedNamespace.Trim() + "/" + settings.ServiceBusQueueName.Trim()).ToLowerInvariant())));
        _logger = logger;
        _telemetry = telemetry;
    }

    private string Filter => TableClient.CreateQueryFilter($"PartitionKey eq {_partition}");

    public async Task RecordAsync(string incidentId, DocmpProbeCapture capture, bool applied, CancellationToken token)
    {
        var a = capture.Attempt;
        var role = string.Equals(Environment.GetEnvironmentVariable("PROJECT_PULSE_ROLE"), "SERVICEBUS", StringComparison.OrdinalIgnoreCase)
            ? "SERVICEBUS" : "RTA";
        var id = (DateTimeOffset.MaxValue.Ticks - a.CompletedUtc.UtcTicks).ToString("D19", CultureInfo.InvariantCulture) + "-" + a.CorrelationId;
        var item = new DocmpProbeHistoryItem(id, incidentId, role, applied, a);
        // Do not send the bodies to Application Insights or regular console logs.
        try
        {
            _telemetry?.TrackEvent("DocmpRecoveryProbeCompleted", new Dictionary<string, string>
            {
                ["IncidentId"] = incidentId, ["Role"] = role, ["CorrelationId"] = a.CorrelationId,
                ["Healthy"] = a.Healthy.ToString(), ["Reason"] = a.Reason, ["PostAttempted"] = a.PostAttempted.ToString(),
                ["TransportStatus"] = a.TransportStatus?.ToString() ?? "",
                ["JsonErrorCode"] = a.Result?.ErrorCode ?? "", ["JsonStatus"] = a.Result?.JsonStatus?.ToString() ?? "",
                ["ExpectedErrorCode"] = a.ExpectedErrorCode, ["ExpectedJsonStatus"] = a.ExpectedStatus.ToString(),
                ["ResponseTokenPresent"] = a.Result?.ResponseTokenPresent.ToString() ?? "",
                ["ResponseTokenValid"] = a.Result?.ResponseTokenValid.ToString() ?? "",
                ["SharedStateUpdated"] = applied.ToString(), ["ErrorType"] = a.ErrorType ?? "",
                ["GatewayStatus"] = a.GatewayStatus?.ToString() ?? "",
                ["BackendUnavailableMarker"] = a.Result?.UnavailableMarker.ToString() ?? ""
            }, new Dictionary<string, double> { ["DurationMs"] = (a.CompletedUtc - a.StartedUtc).TotalMilliseconds });
        }
        catch (Exception ex) { _logger.LogWarning("DOCMP probe telemetry failed. ErrorType={ErrorType}", ex.GetType().Name); }

        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(TimeSpan.FromSeconds(8));
            await _table.CreateIfNotExistsAsync(deadline.Token);
            var entity = new TableEntity(_partition, id) { ["Metadata"] = JsonSerializer.Serialize(item) };
            if (capture.RequestBody is not null) entity["RequestBody"] = capture.RequestBody;
            if (capture.ResponseBody is not null) entity["ResponseBody"] = capture.ResponseBody;
            await _table.UpsertEntityAsync(entity, TableUpdateMode.Replace, deadline.Token);
            // Azure Table queries return ascending RowKey order, newest first with an inverted timestamp.
            var count = 0;
            await foreach (var row in _table.QueryAsync<TableEntity>(Filter, maxPerPage: HistoryLimit,
                select: new[] { "RowKey" }, cancellationToken: deadline.Token))
            {
                if (++count <= HistoryLimit) continue;
                await _table.DeleteEntityAsync(_partition, row.RowKey, ETag.All, deadline.Token);
            }
        }
        catch (Exception ex) when (!token.IsCancellationRequested)
        {
            _logger.LogWarning("DOCMP probe history storage failed. CorrelationId={CorrelationId} ErrorType={ErrorType}", a.CorrelationId, ex.GetType().Name);
        }
    }

    public async Task<IReadOnlyList<DocmpProbeHistoryItem>> ListAsync(CancellationToken token)
    {
        var items = new List<DocmpProbeHistoryItem>();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            await foreach (var row in _table.QueryAsync<TableEntity>(Filter, maxPerPage: HistoryLimit,
                select: new[] { "Metadata" }, cancellationToken: deadline.Token))
            {
                var item = JsonSerializer.Deserialize<DocmpProbeHistoryItem>(row.GetString("Metadata")!);
                if (item is not null) items.Add(item);
                if (items.Count >= HistoryLimit) break;
            }
        }
        catch (RequestFailedException ex) when (ex.Status == 404) { }
        return items;
    }

    public async Task<DocmpProbeHistoryDetail?> GetAsync(string id, CancellationToken token)
    {
        if (id.Length != 56 || id[19] != '-' || !long.TryParse(id[..19], out _) ||
            !Guid.TryParseExact(id[20..], "D", out _)) return null;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        var row = await _table.GetEntityIfExistsAsync<TableEntity>(_partition, id, cancellationToken: deadline.Token);
        if (!row.HasValue) return null;
        var item = JsonSerializer.Deserialize<DocmpProbeHistoryItem>(row.Value.GetString("Metadata")!);
        return item is null ? null : new(item, row.Value.GetString("RequestBody"), row.Value.GetString("ResponseBody"));
    }
}
