using Azure;
using Azure.Data.Tables;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProjectPulse.Processor.Options;

namespace ProjectPulse.Processor.Services;

public interface IRtaNotificationClient
{
    bool IsConfigured { get; }

    Task<bool> SendIncidentAsync(string failureSource, string failureType, string locationIdentifier,
        string emailBody, IReadOnlyDictionary<string, string> attributes, CancellationToken cancellationToken);

    Task<bool> SendFailureAsync(
        JsonElement? rtaItem,
        string failureSource,
        string failureType,
        string locationIdentifier,
        string emailBody,
        IReadOnlyDictionary<string, string> attributes,
        CancellationToken cancellationToken);
}

public sealed class RtaNotificationClient(
    IHttpClientFactory httpClientFactory,
    IAuthHeaderProvider authHeaderProvider,
    IOptions<ClaimProcessorOptions> options,
    IntegrationOutageState outage,
    ILogger<RtaNotificationClient> logger) : IRtaNotificationClient
{
    private const string Subject = "Error occurred within RTA DocMP Integration Application";
    private static readonly JsonSerializerOptions NotificationJsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
    private readonly ClaimProcessorOptions _options = options.Value;

    // Only replicas able to send authenticated notifications may take the shared alert lease.
    public bool IsConfigured => TryGetEndpoint(_options, out var endpoint) && endpoint is not null &&
        TryResolveNotificationApiKey(_options, endpoint, out _, out _);

    internal static bool TryGetEndpoint(ClaimProcessorOptions settings, out Uri? endpoint)
    {
        endpoint = null;
        if (string.IsNullOrWhiteSpace(settings.RTANotificationsBaseURL)) return false;
        try
        {
            var baseAddress = EndpointUri.NormalizeBaseAddress(settings.RTANotificationsBaseURL, nameof(settings.RTANotificationsBaseURL));
            var path = string.IsNullOrWhiteSpace(settings.RTANotificationsPath) ? "/admin/notifications" : settings.RTANotificationsPath;
            endpoint = EndpointUri.Combine(baseAddress, path);
            return true;
        }
        catch (UriFormatException) { return false; }
    }

    // Notification POSTs require an API key. Never silently fall back to bearer-only
    // authentication, and never forward the ordinary RTA key to an unapproved origin.
    // The reason values are safe to use in logs and in the configuration checklist.
    internal static bool TryResolveNotificationApiKey(ClaimProcessorOptions settings, Uri endpoint,
        out string? key, out string reason)
    {
        key = null;
        if (!string.IsNullOrWhiteSpace(settings.RTANotificationsApiKey))
        {
            key = settings.RTANotificationsApiKey;
            reason = "Dedicated notification API key is configured.";
        }
        else
        {
            var sameOrigin = Uri.TryCreate(settings.AppApiBaseUrl, UriKind.Absolute, out var appUri)
                && string.Equals(appUri.GetLeftPart(UriPartial.Authority), endpoint.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase);
            var reuseSetting = settings.RTANotificationsUseRtaApiKey;
            if (!string.IsNullOrWhiteSpace(reuseSetting))
            {
                if (!bool.TryParse(reuseSetting, out var reuse))
                {
                    reason = "RTANotificationsUseRtaApiKey must be true, false or unset.";
                    return false;
                }
                if (!reuse)
                {
                    reason = "Shared key reuse is disabled. Configure RTANotificationsApiKey; bearer-only notifications are not allowed.";
                    return false;
                }
            }
            else if (!sameOrigin)
            {
                reason = "Separate notification origin requires RTANotificationsApiKey or explicit RTANotificationsUseRtaApiKey=true.";
                return false;
            }

            key = RtaApiKeyHeader.GetConfiguredKey(settings);
            reason = "Existing RTA API key is configured for notifications.";
        }

        if (string.IsNullOrWhiteSpace(key))
        {
            reason = "Required API key is missing. Configure x-api-key or RTANotificationsApiKey.";
            return false;
        }
        if (key.Any(char.IsControl))
        {
            reason = "Configured API key contains invalid control characters.";
            key = null;
            return false;
        }
        return true;
    }

    private static async Task<string> GetValidationFieldsAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        // Log only structured validation field names, not the response body, credentials or values.
        try
        {
            if (response.Content.Headers.ContentLength is > 16384) return "not-read";
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (body.Length > 16384) return "not-read";
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty("errors", out var errors) ||
                errors.ValueKind != JsonValueKind.Object) return "none";
            var fields = errors.EnumerateObject()
                .Select(property => property.Name)
                .Where(name => name.Length is > 0 and <= 128 && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '.' or '$' or '[' or ']'))
                .Take(10);
            return string.Join(",", fields);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested &&
            ex is JsonException or HttpRequestException or InvalidOperationException)
        {
            return "unavailable";
        }
    }

    private readonly SemaphoreSlim _notificationGate = new(1, 1);
    private DateTimeOffset _nextNotificationUtc = DateTimeOffset.MinValue;

    // IntegrationRecoveryWorker already holds the persisted incident notification reservation.
    public Task<bool> SendIncidentAsync(string failureSource, string failureType, string locationIdentifier,
        string emailBody, IReadOnlyDictionary<string, string> attributes, CancellationToken cancellationToken) =>
        SendCoreAsync(null, failureSource, failureType, locationIdentifier, emailBody, attributes, cancellationToken);

    public async Task<bool> SendFailureAsync(
        JsonElement? rtaItem,
        string failureSource,
        string failureType,
        string locationIdentifier,
        string emailBody,
        IReadOnlyDictionary<string, string> attributes,
        CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            logger.LogWarning("RTA notification not sent: notification endpoint or required API key is not configured. See configuration checklist.");
            return false;
        }

        // An active incident has its own notification reservation shared across both roles.
        // Keep record-specific failures in history and RTA writeback; do not send duplicate incident emails.
        var incident = await outage.GetAsync(cancellationToken);
        if (!incident.StorageAvailable || incident.Active) return false;
        // A missed APIM deadline is already logged and belongs to the integration outage, not a new incident.
        if (failureType == "APIM_RETRY_DEADLINE_MISSED") return false;

        await _notificationGate.WaitAsync(cancellationToken);
        try
        {
            if (DateTimeOffset.UtcNow < _nextNotificationUtc)
                return false;

            var storage = Environment.GetEnvironmentVariable("RequestHistoryStorageConnectionString")
                ?? Environment.GetEnvironmentVariable("AzureWebJobsStorage");
            if (string.IsNullOrWhiteSpace(storage))
            {
                logger.LogError("Consolidated notification requires shared request history storage.");
                return false;
            }

            var table = new TableClient(storage, _options.RequestHistoryTableName);
            await table.CreateIfNotExistsAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var repeat = int.TryParse(Environment.GetEnvironmentVariable("RTA_NOTIFICATION_REPEAT_SECONDS"), out var seconds)
                ? Math.Clamp(seconds, 60, 86400) : 3600;
            var rowKey = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(
                (_options.ServiceBusFullyQualifiedNamespace.Trim() + "/" + _options.ServiceBusQueueName.Trim()).ToLowerInvariant())));
            var existing = await table.GetEntityIfExistsAsync<TableEntity>("!notifications", rowKey, cancellationToken: cancellationToken);
            if (existing.HasValue && existing.Value.GetDateTimeOffset("NextUtc") is DateTimeOffset next && next > now)
            {
                _nextNotificationUtc = next;
                return false;
            }

            var reservation = new TableEntity("!notifications", rowKey)
            {
                ["NextUtc"] = now.AddSeconds(repeat),
                ["Owner"] = Guid.NewGuid().ToString("N")
            };
            try
            {
                if (existing.HasValue)
                    await table.UpdateEntityAsync(reservation, existing.Value.ETag, TableUpdateMode.Replace, cancellationToken);
                else
                    await table.AddEntityAsync(reservation, cancellationToken);
            }
            catch (RequestFailedException ex) when (ex.Status is 409 or 412)
            {
                return false;
            }

            _nextNotificationUtc = now.AddSeconds(repeat);
            // Keep the original RTA JSON structure and failure diagnostics but omit record identifiers
            // from a notification that represents an entire integration rather than a single claim.
            var consolidatedAttributes = attributes.Where(a => a.Key is not ("CORRELATION_ID" or "REQUEST_ID" or "REQUEST_QUEUE_ID" or "RETRY_ATTEMPT" or "RETRY_UNTIL_UTC"))
                .ToDictionary(a => a.Key, a => a.Value);
            var sent = await SendCoreAsync(null, failureSource, failureType, locationIdentifier,
                "Project Pulse has detected a critical integration failure that is preventing normal request processing. Please investigate the Project Pulse application logs for additional details.",
                consolidatedAttributes, cancellationToken);
            if (!sent)
            {
                // Retry after a short cooldown rather than flooding a failing notification endpoint.
                var current = await table.GetEntityIfExistsAsync<TableEntity>("!notifications", rowKey, cancellationToken: cancellationToken);
                if (current.HasValue && current.Value.GetString("Owner") == reservation.GetString("Owner"))
                {
                    var retryAt = DateTimeOffset.UtcNow.AddSeconds(60);
                    current.Value["NextUtc"] = retryAt;
                    await table.UpdateEntityAsync(current.Value, current.Value.ETag, TableUpdateMode.Replace, cancellationToken);
                    _nextNotificationUtc = retryAt;
                }
            }
            return sent;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Consolidated notification coordination failed.");
            return false;
        }
        finally
        {
            _notificationGate.Release();
        }
    }

    private async Task<bool> SendCoreAsync(
        JsonElement? rtaItem, string failureSource, string failureType,
        string locationIdentifier, string emailBody,
        IReadOnlyDictionary<string, string> attributes, CancellationToken cancellationToken)
    {
        if (!TryGetEndpoint(_options, out var endpoint) || endpoint is null)
        {
            logger.LogError(
                "RTA notification was not sent: RTANotificationsBaseURL or RTANotificationsPath is missing or invalid. Source={Source} Type={Type}",
                failureSource, failureType);
            return false;
        }
        var endpointForLogs = endpoint.GetLeftPart(UriPartial.Path);
        if (!TryResolveNotificationApiKey(_options, endpoint, out var apiKey, out var keyReason))
        {
            logger.LogError("RTA notification was not sent: required x-api-key unavailable. Reason={Reason} Source={Source} Type={Type}",
                keyReason, failureSource, failureType);
            return false;
        }

        var notificationAttributes = new List<NotificationAttribute>
        {
            new("FAILURE_SOURCE", failureSource),
            new("FAILURE_TYPE", failureType)
        };

        AddItemAttribute(rtaItem, notificationAttributes, "REQUEST_TYPE");
        AddItemAttribute(rtaItem, notificationAttributes, "CORRELATION_ID");
        foreach (var attribute in attributes)
        {
            notificationAttributes.Add(new NotificationAttribute(
                attribute.Key,
                Limit(attribute.Value, 1000)));
        }

        var payload = new NotificationPayload(
            ExternalCorrelationId: null,
            Source: "PULSE",
            LocationIdentifier: locationIdentifier,
            EmailSubject: Subject,
            EmailBody: Limit(emailBody, 4000),
            RequestId: GetLong(rtaItem, "REQUEST_ID"),
            RequestQueueId: GetLong(rtaItem, "REQUEST_QUEUE_ID"),
            NotificationAttrs: notificationAttributes);

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/plain"));
        request.Content = new StringContent(
            JsonSerializer.Serialize(payload, NotificationJsonOptions),
            Encoding.UTF8,
            "application/json");

        try
        {
            if (!request.Headers.TryAddWithoutValidation("x-api-key", apiKey))
            {
                logger.LogError("RTA notification was not sent: required x-api-key header could not be attached.");
                return false;
            }
            logger.LogInformation(
                "RTA admin notification preparing POST. Endpoint={Endpoint} Source={Source} Type={Type} ApiKeyAttached={ApiKeyAttached} BearerScopeConfigured={BearerScopeConfigured}",
                endpointForLogs, failureSource, failureType, request.Headers.Contains("x-api-key"),
                !string.IsNullOrWhiteSpace(_options.AppApiScope));
            await authHeaderProvider.ApplyBearerTokenAsync(request, _options.AppApiScope, cancellationToken);
            var client = httpClientFactory.CreateClient("RtaNotifications");
            logger.LogInformation(
                "RTA admin notification attempting POST. Endpoint={Endpoint} BearerAttached={BearerAttached}",
                endpointForLogs, request.Headers.Authorization is not null);
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var fields = await GetValidationFieldsAsync(response, cancellationToken);
                logger.LogError(
                    "RTA admin notification failed. HTTP {StatusCode} from {Endpoint}. Source={Source} Type={Type} ValidationFields={ValidationFields}",
                    (int)response.StatusCode, endpointForLogs, failureSource, failureType, fields);
                return false;
            }

            logger.LogWarning(
                "RTA admin notification accepted. HTTP {StatusCode} Endpoint={Endpoint} Source={Source} Type={Type} RequestId={RequestId} RequestQueueId={RequestQueueId}",
                (int)response.StatusCode, endpointForLogs, failureSource, failureType, payload.RequestId, payload.RequestQueueId);
            return true;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(
                ex,
                "RTA admin notification request failed. Endpoint={Endpoint} Source={Source} Type={Type}",
                endpointForLogs, failureSource, failureType);
            return false;
        }
    }

    private static void AddItemAttribute(
        JsonElement? item,
        ICollection<NotificationAttribute> attributes,
        string propertyName)
    {
        var value = GetScalar(item, propertyName);
        if (!string.IsNullOrWhiteSpace(value))
        {
            attributes.Add(new NotificationAttribute(propertyName, Limit(value, 1000)));
        }
    }

    private static long? GetLong(JsonElement? item, string propertyName)
    {
        var value = GetScalar(item, propertyName);
        return long.TryParse(value, out var parsed) ? parsed : null;
    }

    private static string? GetScalar(JsonElement? item, string propertyName)
    {
        if (!item.HasValue || item.Value.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var property in item.Value.EnumerateObject())
        {
            if (!string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase) ||
                property.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            {
                continue;
            }

            return property.Value.ValueKind == JsonValueKind.String
                ? property.Value.GetString()
                : property.Value.ToString();
        }

        return null;
    }

    private static string Limit(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
    }

    private sealed record NotificationPayload(
        [property: JsonPropertyName("EXTERNAL_CORRELATION_ID")]
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        string? ExternalCorrelationId,
        [property: JsonPropertyName("SOURCE")] string Source,
        [property: JsonPropertyName("LOCATION_IDENTIFIER")] string LocationIdentifier,
        [property: JsonPropertyName("EMAIL_SUBJECT")] string EmailSubject,
        [property: JsonPropertyName("EMAIL_BODY")] string EmailBody,
        [property: JsonPropertyName("REQUEST_ID")] long? RequestId,
        [property: JsonPropertyName("REQUEST_QUEUE_ID")] long? RequestQueueId,
        [property: JsonPropertyName("NOTIFICATION_ATTRS")] IReadOnlyList<NotificationAttribute> NotificationAttrs);

    private sealed record NotificationAttribute(
        [property: JsonPropertyName("NAME")] string Name,
        [property: JsonPropertyName("VALUE")] string Value);
}


