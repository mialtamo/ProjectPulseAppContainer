using Azure;
using Azure.Data.Tables;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using ProjectPulse.Processor.Options;

namespace ProjectPulse.Processor.Services;

public sealed record IntegrationOutageSnapshot(
    string IncidentId, DateTimeOffset StartedUtc, bool RequiresDocmpProbe, bool StorageAvailable = true, DateTimeOffset LastRecoveredUtc = default)
{
    public bool Active => IncidentId.Length != 0;
    public static IntegrationOutageSnapshot Healthy { get; } = new("", DateTimeOffset.MinValue, false);
}

public sealed record IntegrationOutageWork(IntegrationOutageSnapshot Incident, string Owner, bool IsProbe);

/// <summary>Shared, durable outage latch and work reservations for both application roles.</summary>
public sealed class IntegrationOutageState
{
    private const string Partition = "!integration";
    private readonly TableClient _table;
    private readonly string _key;
    private readonly ILogger<IntegrationOutageState> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IntegrationOutageSnapshot _cached = IntegrationOutageSnapshot.Healthy;
    private DateTimeOffset _cacheUntil;
    private bool _initialized;
    private DateTimeOffset? _pendingSince;
    private bool _pendingDocmp;
    public static int ProbeSeconds => ReadSeconds("DOCMP_RECOVERY_PROBE_SECONDS", 60, 5, 3600);
    public static int NotificationSeconds => ReadSeconds("RTA_NOTIFICATION_REPEAT_SECONDS", 3600, 60, 86400);

    public IntegrationOutageState(IOptions<ClaimProcessorOptions> options, ILogger<IntegrationOutageState> logger)
    {
        var settings = options.Value;
        var connection = Environment.GetEnvironmentVariable("RequestHistoryStorageConnectionString")
            ?? Environment.GetEnvironmentVariable("AzureWebJobsStorage")
            ?? throw new InvalidOperationException("Shared outage coordination requires request history storage.");
        _table = new TableClient(connection, settings.RequestHistoryTableName);
        _key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            (settings.ServiceBusFullyQualifiedNamespace.Trim() + "/" + settings.ServiceBusQueueName.Trim()).ToLowerInvariant())));
        _logger = logger;
    }

    public async Task<IntegrationOutageSnapshot> GetAsync(CancellationToken token)
    {
        await _gate.WaitAsync(token);
        try
        {
            if (_pendingSince is null && DateTimeOffset.UtcNow < _cacheUntil) return _cached;
            if (_pendingSince is not null) await PersistPendingAsync(token);
            return Cache(await ReadAsync(token));
        }
        catch (Exception ex) when (!token.IsCancellationRequested)
        {
            return StorageUnavailable(ex);
        }
        finally { _gate.Release(); }
    }

    public async Task ObserveFailureAsync(bool requiresDocmpProbe, CancellationToken token)
    {
        await _gate.WaitAsync(token);
        try
        {
            // Coalesce concurrent failures locally, then use an ETag for cross-replica coordination.
            if (_pendingSince is null && _cached.Active && _cached.StorageAvailable &&
                (!requiresDocmpProbe || _cached.RequiresDocmpProbe) && DateTimeOffset.UtcNow < _cacheUntil)
                return;
            _pendingSince ??= DateTimeOffset.UtcNow;
            _pendingDocmp |= requiresDocmpProbe;
            await PersistPendingAsync(token);
        }
        catch (Exception ex) when (!token.IsCancellationRequested)
        {
            StorageUnavailable(ex); // Retain the pending latch and retry persistence on the next read.
        }
        finally { _gate.Release(); }
    }

    private async Task PersistPendingAsync(CancellationToken token)
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            var row = await ReadAsync(token);
            var snapshot = Snapshot(row);
            if (snapshot.Active && (!_pendingDocmp || snapshot.RequiresDocmpProbe))
            {
                Cache(row);
                _pendingSince = null;
                _pendingDocmp = false;
                return;
            }
            var now = DateTimeOffset.UtcNow;
            var write = row ?? new TableEntity(Partition, _key);
            if (!snapshot.Active)
            {
                write["IncidentId"] = Guid.NewGuid().ToString("N");
                write["StartedUtc"] = _pendingSince ?? now;
                write["NextNotificationUtc"] = now;
                write["NotificationOwner"] = "";
                write["LastNotificationUtc"] = DateTimeOffset.UnixEpoch;
                write["LastFailedProbeUtc"] = DateTimeOffset.UnixEpoch;
            }
            write["RequiresDocmpProbe"] = _pendingDocmp || snapshot.RequiresDocmpProbe;
            write["NextProbeUtc"] = now.AddSeconds(ProbeSeconds);
            write["ProbeOwner"] = "";
            if (!await TryWriteAsync(write, row is null, token)) continue;
            Cache(write);
            _pendingSince = null;
            _pendingDocmp = false;
            _logger.LogWarning("Shared integration outage active. Incident={IncidentId} DOCMPProbeRequired={RequiresProbe}",
                _cached.IncidentId, _cached.RequiresDocmpProbe);
            return;
        }
        throw new InvalidOperationException("Could not reserve an integration outage after concurrent updates.");
    }

    public async Task<IntegrationOutageWork?> TryTakeWorkAsync(CancellationToken token, bool allowNotifications = true, bool allowDocmpProbe = true, bool allowGatewayProbe = true)
    {
        await _gate.WaitAsync(token);
        try
        {
            if (_pendingSince is not null) await PersistPendingAsync(token);
            var row = await ReadAsync(token);
            var incident = Cache(row);
            if (!incident.Active || row is null) return null;
            var now = DateTimeOffset.UtcNow;
            // Give the first alert priority if it is due, even when a restarted worker
            // finds a probe already due. Reminders never take priority over recovery.
            var lastNotification = row.GetDateTimeOffset("LastNotificationUtc") ?? DateTimeOffset.MinValue;
            var lastFailedProbe = row.GetDateTimeOffset("LastFailedProbeUtc") ?? DateTimeOffset.MinValue;
            var firstAlert = lastNotification < incident.StartedUtc;
            var notificationDue = allowNotifications &&
                (row.GetDateTimeOffset("NextNotificationUtc") ?? now) <= now &&
                (firstAlert || (lastFailedProbe > lastNotification && string.IsNullOrEmpty(row.GetString("ProbeOwner"))));
            var probeEligible = incident.RequiresDocmpProbe ? allowDocmpProbe : allowGatewayProbe;
            var probeDue = probeEligible && (row.GetDateTimeOffset("NextProbeUtc") ?? now) <= now;
            if (!notificationDue && !probeDue) return null;
            var probe = probeDue && !(notificationDue && firstAlert);
            var owner = Guid.NewGuid().ToString("N");
            row[probe ? "ProbeOwner" : "NotificationOwner"] = owner;
            // Lease exceeds the bounded HTTP work timeout; it also permits recovery after a replica dies.
            row[probe ? "NextProbeUtc" : "NextNotificationUtc"] = now.AddMinutes(2);
            return await TryWriteAsync(row, false, token) ? new(incident, owner, probe) : null;
        }
        catch (Exception ex) when (!token.IsCancellationRequested)
        {
            StorageUnavailable(ex);
            return null;
        }
        finally { _gate.Release(); }
    }

    public async Task<bool> CompleteWorkAsync(IntegrationOutageWork work, bool success, CancellationToken token)
    {
        await _gate.WaitAsync(token);
        try
        {
            for (var attempt = 0; attempt < 8; attempt++)
            {
                var row = await ReadAsync(token);
                var incident = Cache(row);
                var ownerProperty = work.IsProbe ? "ProbeOwner" : "NotificationOwner";
                if (row is null || incident.IncidentId != work.Incident.IncidentId ||
                    row.GetString(ownerProperty) != work.Owner)
                {
                    _logger.LogWarning("Integration work completion ignored: incident or lease owner changed. Incident={IncidentId} Probe={IsProbe}",
                        work.Incident.IncidentId, work.IsProbe);
                    return false;
                }
                var now = DateTimeOffset.UtcNow;
                row[ownerProperty] = "";
                if (work.IsProbe && success)
                {
                    row["IncidentId"] = "";
                    row["LastRecoveredUtc"] = now;
                    row["RequiresDocmpProbe"] = false;
                    row["NotificationOwner"] = "";
                }
                else
                {
                    row[work.IsProbe ? "NextProbeUtc" : "NextNotificationUtc"] =
                        now.AddSeconds(work.IsProbe ? ProbeSeconds : success ? NotificationSeconds : 60);
                    if (work.IsProbe && !success) row["LastFailedProbeUtc"] = now;
                    if (!work.IsProbe && success) row["LastNotificationUtc"] = now;
                }
                if (!await TryWriteAsync(row, false, token)) continue;
                Cache(row);
                if (work.IsProbe && success)
                    _logger.LogInformation("Shared integration outage recovered. Incident={IncidentId}", work.Incident.IncidentId);
                return true;
            }
            throw new InvalidOperationException("Could not complete shared outage work after concurrent updates.");
        }
        catch (Exception ex) when (!token.IsCancellationRequested)
        {
            StorageUnavailable(ex);
            return false;
        }
        finally { _gate.Release(); }
    }

    private async Task<TableEntity?> ReadAsync(CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        if (!_initialized)
        {
            await _table.CreateIfNotExistsAsync(deadline.Token);
            _initialized = true;
        }
        var result = await _table.GetEntityIfExistsAsync<TableEntity>(Partition, _key, cancellationToken: deadline.Token);
        return result.HasValue ? result.Value : null;
    }

    private async Task<bool> TryWriteAsync(TableEntity row, bool create, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            if (create) await _table.AddEntityAsync(row, deadline.Token);
            else await _table.UpdateEntityAsync(row, row.ETag, TableUpdateMode.Replace, deadline.Token);
            return true;
        }
        catch (RequestFailedException ex) when (ex.Status is 409 or 412) { return false; }
    }

    private static IntegrationOutageSnapshot Snapshot(TableEntity? row) =>
        new(row?.GetString("IncidentId") ?? "", row?.GetDateTimeOffset("StartedUtc") ?? DateTimeOffset.MinValue,
            row?.GetBoolean("RequiresDocmpProbe") ?? false,
            LastRecoveredUtc: row?.GetDateTimeOffset("LastRecoveredUtc") ?? DateTimeOffset.MinValue);

    private IntegrationOutageSnapshot Cache(TableEntity? row)
    {
        _cached = Snapshot(row);
        _cacheUntil = DateTimeOffset.UtcNow.AddSeconds(1);
        return _cached;
    }

    private IntegrationOutageSnapshot StorageUnavailable(Exception ex)
    {
        _logger.LogError(ex, "Shared outage state unavailable. Suspending real APIM calls until coordination storage is reachable.");
        _cacheUntil = DateTimeOffset.UtcNow.AddSeconds(1);
        _cached = _cached with { StorageAvailable = false };
        return _cached;
    }

    private static int ReadSeconds(string name, int fallback, int min, int max) =>
        int.TryParse(Environment.GetEnvironmentVariable(name), out var value) ? Math.Clamp(value, min, max) : fallback;
}


