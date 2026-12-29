using System.Text.Json;
using System.Globalization;
using System.Net.Sockets;
using Azure.Core;
using Azure.Identity;
using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;
using Microsoft.Extensions.Options;
using ProjectPulse.Processor.ContainerApp;
using ProjectPulse.Processor.Options;
using ProjectPulse.Processor.Models;
using ProjectPulse.Processor.Services;
using ProjectPulse.Processor.Web;

var builder = WebApplication.CreateBuilder(args);
var configuredRole = builder.Configuration["PROJECT_PULSE_ROLE"];
var roleIsValid = ProjectPulseRoleResolver.TryResolve(configuredRole, out var projectPulseRole);
var projectPulseRoleName = roleIsValid ? projectPulseRole.ToConfigurationValue() : "INVALID";
var projectPulseBuildVersion = Environment.GetEnvironmentVariable("PROJECT_PULSE_BUILD_VERSION") ?? "unknown";
var projectPulseEnvironment = Environment.GetEnvironmentVariable("PROJECT_PULSE_ENVIRONMENT");
projectPulseEnvironment = string.IsNullOrWhiteSpace(projectPulseEnvironment) ? "UNKNOWN" : projectPulseEnvironment.Trim();
var requestHistoryStorageConfigured = !string.IsNullOrWhiteSpace(
    Environment.GetEnvironmentVariable("RequestHistoryStorageConnectionString")
    ?? Environment.GetEnvironmentVariable("AzureWebJobsStorage"));

builder.Services.AddApplicationInsightsTelemetry();

// Keep option binding lazy so a bad value cannot prevent the web host from serving diagnostics.
builder.Services.AddOptions<ClaimProcessorOptions>()
    .BindConfiguration(string.Empty);

builder.Services.AddSingleton(sp => new ConfigurationChecklist(
    sp.GetRequiredService<IConfiguration>(),
    projectPulseRoleName,
    roleIsValid));

builder.Services.AddSingleton<TokenCredential>(_ => new DefaultAzureCredential());

builder.Services.AddHttpClient("AppApi", (sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<ClaimProcessorOptions>>().Value;
    client.BaseAddress = EndpointUri.NormalizeBaseAddress(options.AppApiBaseUrl, nameof(options.AppApiBaseUrl));
    client.Timeout = TimeSpan.FromSeconds(options.AppApiTimeoutSeconds);
});

builder.Services.AddHttpClient("Apim", (sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<ClaimProcessorOptions>>().Value;
    client.BaseAddress = EndpointUri.NormalizeBaseAddress(options.ApimBaseUrl, nameof(options.ApimBaseUrl));
    client.Timeout = Timeout.InfiniteTimeSpan;
});

builder.Services.AddHttpClient("RtaNotifications", client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
})
// Never forward the configured notification API key to a redirect destination.
.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

builder.Services.AddHttpClient("HealthCheck", client =>
{
    client.Timeout = TimeSpan.FromSeconds(3);
});

builder.Services.AddSingleton(sp =>
{
    var options = sp.GetRequiredService<IOptions<ClaimProcessorOptions>>().Value;
    var credential = sp.GetRequiredService<TokenCredential>();
    return new ServiceBusClient(options.ServiceBusFullyQualifiedNamespace, credential);
});

builder.Services.AddSingleton(sp =>
{
    var options = sp.GetRequiredService<IOptions<ClaimProcessorOptions>>().Value;
    var credential = sp.GetRequiredService<TokenCredential>();
    return new ServiceBusAdministrationClient(options.ServiceBusFullyQualifiedNamespace, credential);
});
builder.Services.AddSingleton<ServiceBusQueueHealthService>();

builder.Services.AddSingleton<IAuthHeaderProvider, ManagedIdentityAuthHeaderProvider>();
builder.Services.AddSingleton<IHealthGate, HealthGate>();
builder.Services.AddSingleton<IAppApiClient, AppApiClient>();
builder.Services.AddSingleton<IRtaNotificationClient, RtaNotificationClient>();
builder.Services.AddSingleton<IRetryQueue, ServiceBusRetryQueue>();
builder.Services.AddSingleton<IRequestHistoryStore, AzureStorageRequestHistoryStore>();
builder.Services.AddSingleton<IPollBatchLedger, AzureStoragePollBatchLedger>();
builder.Services.AddSingleton<PayloadTransformer>();
builder.Services.AddSingleton<ProcessingConcurrencyGates>();
builder.Services.AddSingleton<IClaimProcessor, ClaimProcessor>();
builder.Services.AddSingleton<OutboundCircuitBreaker>();
builder.Services.AddSingleton<ApimOutageTracker>();
builder.Services.AddSingleton<IntegrationOutageState>();
builder.Services.AddSingleton<DocmpRecoveryProbe>();
builder.Services.AddSingleton<DocmpProbeHistoryStore>();
builder.Services.AddSingleton<IntegrationRecoveryWorker>();
builder.Services.AddSingleton<IClaimPollingTrigger, ClaimPollingTrigger>();

builder.Services.AddSingleton<ClaimPollingWorker>();
builder.Services.AddSingleton<ServiceBusWorker>();
builder.Services.AddSingleton<RequestHistoryAutoCleanupWorker>();
builder.Services.AddSingleton<IHostedService>(sp => new ConfigurationGatedHostedService(
    sp,
    sp.GetRequiredService<ConfigurationChecklist>(),
    projectPulseRole,
    roleIsValid,
    requestHistoryStorageConfigured,
    sp.GetRequiredService<ILogger<ConfigurationGatedHostedService>>()));

var app = builder.Build();
long lastChecklistProbeAt = 0;
var authSetting = builder.Configuration["APIM_AUTHENTICATION_ENABLED"];
var apimAuthenticationEnabled = !bool.TryParse(authSetting, out var parsedAuthSetting) || parsedAuthSetting;
if (!apimAuthenticationEnabled)
{
    app.Logger.LogWarning(
        "APIM authentication is disabled by APIM_AUTHENTICATION_ENABLED=false. Project Pulse will not send an APIM bearer token. APIM response-token validation remains enabled.");
}

var adminAuditLogger = app.Services.GetRequiredService<ILoggerFactory>()
    .CreateLogger("ProjectPulse.AdminAudit");

app.MapGet("/", (HttpContext context) =>
{
    context.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
    context.Response.Headers.Pragma = "no-cache";
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Content-Security-Policy"] =
        "default-src 'none'; img-src 'self' https://raw.githubusercontent.com; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'self'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'";

    return Results.Content(
        RuntimeSecurityStatus.AddBanner(
            UiPages.LandingPage(
                projectPulseBuildVersion,
                projectPulseEnvironment,
                projectPulseRoleName), projectPulseRole == ProjectPulseRole.Rta),
        "text/html; charset=utf-8");
});

app.MapGet("/pulse", () => Results.Redirect("/"));

app.MapGet("/version", () => Results.Ok(new
{
    version = projectPulseBuildVersion,
    role = projectPulseRoleName,
    environment = projectPulseEnvironment,
    runtimeSecurity = new
    {
        dotNetVersion = RuntimeSecurityStatus.DotNetVersion,
        aspNetCoreVersion = RuntimeSecurityStatus.AspNetCoreVersion,
        minimumRequiredVersion = RuntimeSecurityStatus.MinimumRequiredVersion.ToString(),
        requirementMet = RuntimeSecurityStatus.IsSupported,
        rtaPollingBlocked = projectPulseRole == ProjectPulseRole.Rta && !RuntimeSecurityStatus.IsSupported
    }
}));

app.MapPost("/checklist/probes", async (
    HttpContext context,
    ConfigurationChecklist checklist,
    IHealthGate healthGate,
    ILoggerFactory loggerFactory,
    CancellationToken cancellationToken) =>
{
    if (!string.Equals(context.Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.Ordinal))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    context.Response.Headers.CacheControl = "no-store";
    if (projectPulseRole == ProjectPulseRole.Rta && !RuntimeSecurityStatus.IsSupported)
    {
        return Results.Json(new { allHealthy = false, error = "RTA polling suspended. " + RuntimeSecurityStatus.Message },
            statusCode: StatusCodes.Status409Conflict);
    }

    var report = checklist.Evaluate();
    if (!report.CanStartWorker)
    {
        return Results.Json(new
        {
            allHealthy = false,
            error = "Fix the blocked configuration settings before running connection checks.",
            checks = report.Checks
                .Where(check => check.Status == "Blocked")
                .Select(check => new
                {
                    name = check.Name,
                    isHealthy = false,
                    statusCode = (int?)null,
                    detail = check.Details
                })
        }, statusCode: StatusCodes.Status409Conflict);
    }

    var now = Environment.TickCount64;
    var previous = Interlocked.Read(ref lastChecklistProbeAt);
    if ((previous != 0 && now - previous < 5000)
        || Interlocked.CompareExchange(ref lastChecklistProbeAt, now, previous) != previous)
    {
        return Results.Json(
            new { error = "Please wait a few seconds before verifying again." },
            statusCode: StatusCodes.Status429TooManyRequests);
    }

    try
    {
        using var probeTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        probeTimeout.CancelAfter(TimeSpan.FromSeconds(20));
        var (rtaApi, rtaDatabase, apim) = await healthGate.CheckDetailedAsync(probeTimeout.Token);
        var checks = new[]
        {
            new { name = "RTA API", isHealthy = rtaApi.IsHealthy, statusCode = rtaApi.StatusCode, detail = rtaApi.Detail },
            new { name = "RTA database", isHealthy = rtaDatabase.IsHealthy, statusCode = rtaDatabase.StatusCode, detail = rtaDatabase.Detail },
            new { name = "APIM", isHealthy = apim.IsHealthy, statusCode = apim.StatusCode, detail = apim.Detail }
        };
        return Results.Json(new
        {
            allHealthy = checks.All(check => check.isHealthy),
            checks,
            checkedAt = DateTimeOffset.UtcNow
        });
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
        return Results.Json(new
        {
            allHealthy = false,
            checks = new[]
            {
                new { name = "RTA/API/APIM probe", isHealthy = false, statusCode = (int?)null, detail = "Verification timed out before all checks completed." }
            },
            checkedAt = DateTimeOffset.UtcNow
        });
    }
    catch (Exception ex)
    {
        loggerFactory.CreateLogger("ProjectPulse.ConfigurationChecklist")
            .LogWarning(ex, "Public configuration checklist probes failed.");
        return Results.Json(new
        {
            allHealthy = false,
            checks = new[]
            {
                new { name = "RTA/API/APIM probe", isHealthy = false, statusCode = (int?)null, detail = "Verification could not complete. Check configuration and the replica log stream." }
            },
            checkedAt = DateTimeOffset.UtcNow
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/pulse-health", async (IConfiguration configuration, IHttpClientFactory httpClientFactory) =>
{
    static async Task<bool> CheckHttpAsync(
        IHttpClientFactory clientFactory,
        string? baseUrl,
        string path,
        string? apiKey = null)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(baseUrl)) return false;
            using var client = clientFactory.CreateClient("HealthCheck");
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"{baseUrl.TrimEnd('/')}/{path.TrimStart('/')}");
            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                request.Headers.TryAddWithoutValidation("x-api-key", apiKey);
            }
            using var response = await client.SendAsync(request);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    static async Task<bool> CheckServiceBusAsync(string? host)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(host)) return false;
            using var client = new TcpClient();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            await client.ConnectAsync(host, 5671, cts.Token);
            return client.Connected;
        }
        catch { return false; }
    }

    var appApi = await CheckHttpAsync(
        httpClientFactory,
        configuration["AppApiBaseUrl"],
        configuration["RtaHealthPath"] ?? configuration["AppApiHealthPath"] ?? "/health",
        Environment.GetEnvironmentVariable("x-api-key") ?? configuration["x-api-key"]);

    var apim = await CheckHttpAsync(
        httpClientFactory,
        configuration["ApimBaseUrl"],
        configuration["ApimHealthPath"] ?? "/health");

    var serviceBus = await CheckServiceBusAsync(configuration["ServiceBusFullyQualifiedNamespace"]);

    return Results.Ok(new
    {
        appApi,
        apim,
        serviceBus,
        role = projectPulseRoleName,
        checkedAt = DateTimeOffset.UtcNow
    });
});

var historyJsonOptions = new JsonSerializerOptions
{
    PropertyNamingPolicy = null
};
var cleanupProgressJsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);

app.MapGet("/requests", async (HttpContext context, IRequestHistoryStore store, CancellationToken cancellationToken) =>
{
    var authorization = RequireProjectPulseAdmin(context, redirectToLogin: false);
    if (authorization is not null) return authorization;

    context.Response.Headers.CacheControl = "no-store";
    var limit = int.TryParse(context.Request.Query["limit"], out var requestedLimit)
        ? Math.Clamp(requestedLimit, 1, 1000)
        : 100;
    var pageToken = context.Request.Query["pageToken"].FirstOrDefault();
    var range = context.Request.Query["range"].FirstOrDefault() ?? "24h";
    var nowUtc = DateTimeOffset.UtcNow;
    DateTimeOffset? updatedAfterUtc = range switch
    {
        "5m" => nowUtc.AddMinutes(-5),
        "1h" => nowUtc.AddHours(-1),
        "24h" => nowUtc.AddHours(-24),
        "7d" => nowUtc.AddDays(-7),
        "all" => null,
        _ => nowUtc.AddHours(-24)
    };

    // Keep the first page's cutoff when the browser requests later pages.
    if (pageToken is not null
        && DateTimeOffset.TryParse(
            context.Request.Query["fromUtc"].FirstOrDefault(),
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var pageCutoffUtc))
    {
        updatedAfterUtc = pageCutoffUtc;
    }

    var page = await store.ListAsync(
        limit,
        pageToken,
        context.Request.Query["search"].FirstOrDefault(),
        updatedAfterUtc,
        cancellationToken,
        context.Request.Query["status"].FirstOrDefault(),
        context.Request.Query["destination"].FirstOrDefault(),
        context.Request.Query["role"].FirstOrDefault());
    if (page.NextPageToken is not null)
    {
        context.Response.Headers["X-Next-Page-Token"] = page.NextPageToken;
    }
    if (page.TotalCount is { } totalCount)
    {
        context.Response.Headers["X-Total-Count"] = totalCount.ToString(CultureInfo.InvariantCulture);
    }
    if (updatedAfterUtc is { } rangeStartUtc)
    {
        context.Response.Headers["X-Range-Start-Utc"] = rangeStartUtc.ToString("O", CultureInfo.InvariantCulture);
    }

    return Results.Json(page.Items, historyJsonOptions);
});

app.MapGet("/poll-batches", async (HttpContext context, IPollBatchLedger ledger, CancellationToken cancellationToken) =>
{
    var authorization = RequireProjectPulseAdmin(context, redirectToLogin: false);
    if (authorization is not null) return authorization;

    context.Response.Headers.CacheControl = "no-store";
    var limit = int.TryParse(context.Request.Query["limit"], out var requestedLimit)
        ? Math.Clamp(requestedLimit, 1, 500)
        : 100;
    var range = context.Request.Query["range"].FirstOrDefault() ?? "24h";
    var nowUtc = DateTimeOffset.UtcNow;
    DateTimeOffset? receivedAfterUtc = range switch
    {
        "1h" => nowUtc.AddHours(-1),
        "24h" => nowUtc.AddHours(-24),
        "7d" => nowUtc.AddDays(-7),
        "all" => null,
        _ => nowUtc.AddHours(-24)
    };
    var batches = await ledger.ListAsync(limit, receivedAfterUtc, cancellationToken);
    return Results.Json(batches, historyJsonOptions);
});

app.MapGet("/poll-batches/{pollRunId}", async (
    HttpContext context,
    string pollRunId,
    IPollBatchLedger ledger,
    CancellationToken cancellationToken) =>
{
    var authorization = RequireProjectPulseAdmin(context, redirectToLogin: false);
    if (authorization is not null) return authorization;

    context.Response.Headers.CacheControl = "no-store";
    var batch = await ledger.GetAsync(pollRunId, cancellationToken);
    return batch is null ? Results.NotFound() : Results.Json(batch, historyJsonOptions);
});

app.MapGet("/requests/throughput", async (HttpContext context, IPollBatchLedger ledger, CancellationToken cancellationToken) =>
{
    var authorization = RequireProjectPulseAdmin(context, redirectToLogin: false);
    if (authorization is not null) return authorization;

    context.Response.Headers.CacheControl = "no-store";
    var range = context.Request.Query["range"].FirstOrDefault() ?? "all";
    var nowUtc = DateTimeOffset.UtcNow;
    DateTimeOffset? fromUtc = null;
    DateTimeOffset? toUtc = null;

    switch (range)
    {
        case "all":
            break;
        case "7d":
            fromUtc = nowUtc.AddDays(-7);
            toUtc = nowUtc;
            break;
        case "30d":
            fromUtc = nowUtc.AddDays(-30);
            toUtc = nowUtc;
            break;
        case "365d":
            fromUtc = nowUtc.AddDays(-365);
            toUtc = nowUtc;
            break;
        case "custom":
            if (!DateTimeOffset.TryParse(
                    context.Request.Query["fromUtc"].FirstOrDefault(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var customFromUtc) ||
                !DateTimeOffset.TryParse(
                    context.Request.Query["toUtc"].FirstOrDefault(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var customToUtc) ||
                customFromUtc > customToUtc)
            {
                return Results.BadRequest(new { error = "A valid custom date/time range is required." });
            }

            fromUtc = customFromUtc;
            toUtc = customToUtc;
            break;
        default:
            return Results.BadRequest(new { error = "Unsupported timing range." });
    }

    var throughput = await ledger.GetThroughputAsync(fromUtc, toUtc, cancellationToken);
    return Results.Json(throughput, historyJsonOptions);
});

app.MapGet("/requests/averages", async (HttpContext context, IRequestHistoryStore store, CancellationToken cancellationToken) =>
{
    var authorization = RequireProjectPulseAdmin(context, redirectToLogin: false);
    if (authorization is not null) return authorization;

    context.Response.Headers.CacheControl = "no-store";
    var range = context.Request.Query["range"].FirstOrDefault() ?? "all";
    var nowUtc = DateTimeOffset.UtcNow;
    DateTimeOffset? fromUtc = null;
    DateTimeOffset? toUtc = null;
    var cacheKey = range;

    switch (range)
    {
        case "all":
            break;
        case "7d":
            fromUtc = nowUtc.AddDays(-7);
            toUtc = nowUtc;
            break;
        case "30d":
            fromUtc = nowUtc.AddDays(-30);
            toUtc = nowUtc;
            break;
        case "365d":
            fromUtc = nowUtc.AddDays(-365);
            toUtc = nowUtc;
            break;
        case "custom":
            if (!DateTimeOffset.TryParse(
                    context.Request.Query["fromUtc"].FirstOrDefault(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var customFromUtc) ||
                !DateTimeOffset.TryParse(
                    context.Request.Query["toUtc"].FirstOrDefault(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var customToUtc) ||
                customFromUtc > customToUtc)
            {
                return Results.BadRequest(new { error = "A valid custom date/time range is required." });
            }

            fromUtc = customFromUtc;
            toUtc = customToUtc;
            cacheKey = $"custom:{customFromUtc.UtcTicks}:{customToUtc.UtcTicks}";
            break;
        default:
            return Results.BadRequest(new { error = "Unsupported timing range." });
    }

    var averages = await store.GetTimingAveragesAsync(fromUtc, toUtc, cacheKey, cancellationToken);
    return Results.Json(averages, historyJsonOptions);
});

app.MapGet("/requests/auto-cleanup", async (
    HttpContext context,
    IRequestHistoryStore store,
    CancellationToken cancellationToken) =>
{
    var authorization = RequireProjectPulseAdmin(context, redirectToLogin: false);
    if (authorization is not null) return authorization;

    context.Response.Headers.CacheControl = "no-store";
    var settings = await store.GetAutoCleanupSettingsAsync(cancellationToken);
    return Results.Json(settings, historyJsonOptions);
});

app.MapPut("/requests/auto-cleanup", async (
    HttpContext context,
    RequestHistoryAutoCleanupUpdate? settings,
    IRequestHistoryStore store,
    CancellationToken cancellationToken) =>
{
    var authorization = RequireProjectPulseAdmin(context, redirectToLogin: false);
    if (authorization is not null) return authorization;

    if (!string.Equals(
            context.Request.Headers["X-Requested-With"],
            "XMLHttpRequest",
            StringComparison.Ordinal))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    if (settings is null ||
        settings.RetentionMinutes is < 1 or > 525600 ||
        settings.CheckIntervalMinutes is < 1 or > 1440)
    {
        return Results.BadRequest(new
        {
            error = "Retention must be between 1 minute and 365 days; the check interval must be between 1 minute and 24 hours."
        });
    }

    context.Response.Headers.CacheControl = "no-store";
    var saved = await store.UpdateAutoCleanupSettingsAsync(settings, cancellationToken);
    LogAdminAudit(
        adminAuditLogger,
        context,
        "RequestHistoryAutoCleanupSettings",
        settings.Enabled ? "Enabled" : "Disabled",
        $"retention={settings.RetentionMinutes}m;interval={settings.CheckIntervalMinutes}m");
    return Results.Json(saved, historyJsonOptions);
});

app.MapGet("/requests/cleanup/preview", async (HttpContext context, IRequestHistoryStore store, CancellationToken cancellationToken) =>
{
    var authorization = RequireProjectPulseAdmin(context, redirectToLogin: false);
    if (authorization is not null) return authorization;

    if (!TryGetRequestHistoryCleanupCutoff(
            context.Request.Query["range"].FirstOrDefault(),
            DateTimeOffset.UtcNow,
            out var createdAfterUtc,
            out var rangeLabel))
    {
        return Results.BadRequest(new { error = "Choose all history, the last 24 hours, last week, or last 30 days." });
    }

    context.Response.Headers.CacheControl = "no-store";
    var count = await store.CountForCleanupAsync(createdAfterUtc, cancellationToken);
    return Results.Json(new { range = rangeLabel, count }, historyJsonOptions);
});

app.MapDelete("/requests", async (HttpContext context, IRequestHistoryStore store, CancellationToken cancellationToken) =>
{
    var authorization = RequireProjectPulseAdmin(context, redirectToLogin: false);
    if (authorization is not null) return authorization;

    if (!string.Equals(
            context.Request.Headers["X-Requested-With"],
            "XMLHttpRequest",
            StringComparison.Ordinal))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    if (!TryGetRequestHistoryCleanupCutoff(
            context.Request.Query["range"].FirstOrDefault(),
            DateTimeOffset.UtcNow,
            out var createdAfterUtc,
            out var rangeLabel))
    {
        return Results.BadRequest(new { error = "Choose all history, the last 24 hours, last week, or last 30 days." });
    }

    context.Response.Headers.CacheControl = "no-store";
    var operation = await store.StartCleanupAsync(createdAfterUtc, rangeLabel, cancellationToken);
    LogAdminAudit(adminAuditLogger, context, "RequestHistoryCleanup", "Accepted", rangeLabel);
    return Results.Accepted(
        $"/requests/cleanup/{operation.OperationId}",
        operation);
});

app.MapGet("/requests/cleanup/{operationId}", async (
    HttpContext context,
    string operationId,
    IRequestHistoryStore store,
    CancellationToken cancellationToken) =>
{
    var authorization = RequireProjectPulseAdmin(context, redirectToLogin: false);
    if (authorization is not null) return authorization;

    context.Response.Headers.CacheControl = "no-store";
    var operation = await store.GetCleanupProgressAsync(operationId, cancellationToken);
    return operation is null ? Results.NotFound() : Results.Json(operation, cleanupProgressJsonOptions);
});

app.MapPost("/requests/poll", (HttpContext context, IClaimPollingTrigger pollTrigger) =>
{
    var authorization = RequireProjectPulseAdmin(context, redirectToLogin: false);
    if (authorization is not null) return authorization;

    if (projectPulseRole != ProjectPulseRole.Rta)
    {
        return Results.Conflict(new { error = "Manual polling is available only on the RTA role." });
    }

    if (!string.Equals(
            context.Request.Headers["X-Requested-With"],
            "XMLHttpRequest",
            StringComparison.Ordinal))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    context.Response.Headers.CacheControl = "no-store";
    if (!RuntimeSecurityStatus.IsSupported)
    {
        return Results.Conflict(new { error = "RTA polling suspended. " + RuntimeSecurityStatus.Message });
    }

    var queued = pollTrigger.TryRequestPoll();
    LogAdminAudit(
        adminAuditLogger,
        context,
        "ManualPoll",
        queued ? "Queued" : "AlreadyQueued");
    return Results.Accepted(value: new
    {
        queued = true,
        alreadyQueued = !queued,
        message = queued
            ? "An immediate RTA poll was queued."
            : "An immediate RTA poll is already queued."
    });
});

app.MapGet("/requests/servicebus-health", async (
    HttpContext context,
    ServiceBusQueueHealthService queueHealth,
    IOptions<ClaimProcessorOptions> options,
    ILoggerFactory loggerFactory,
    CancellationToken cancellationToken) =>
{
    var authorization = RequireProjectPulseAdmin(context, redirectToLogin: false);
    if (authorization is not null) return authorization;

    context.Response.Headers.CacheControl = "no-store";
    try
    {
        var snapshot = await queueHealth.GetSnapshotAsync(cancellationToken);
        return Results.Json(snapshot, historyJsonOptions);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
        loggerFactory.CreateLogger("ProjectPulse.ServiceBusHealth").LogWarning(
            ex,
            "Could not read Service Bus health metrics for queue {QueueName}.",
            options.Value.ServiceBusQueueName);
        return Results.Problem(
            title: "Service Bus metrics are unavailable",
            detail: "Check the queue configuration and grant the RTA managed identity Azure Service Bus Data Owner on this queue to read runtime counts and peek messages.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/requests/servicebus-test", async (
    HttpContext context,
    ServiceBusClient serviceBusClient,
    IOptions<ClaimProcessorOptions> options,
    ILoggerFactory loggerFactory,
    CancellationToken cancellationToken) =>
{
    var authorization = RequireProjectPulseAdmin(context, redirectToLogin: false);
    if (authorization is not null) return authorization;

    if (projectPulseRole != ProjectPulseRole.Rta)
    {
        return Results.Conflict(new { error = "Service Bus connectivity testing is available only on the RTA role." });
    }

    if (!string.Equals(
            context.Request.Headers["X-Requested-With"],
            "XMLHttpRequest",
            StringComparison.Ordinal))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    context.Response.Headers.CacheControl = "no-store";
    var testId = Guid.NewGuid().ToString("N");
    var queueName = options.Value.ServiceBusQueueName;
    var logger = loggerFactory.CreateLogger("ProjectPulse.ServiceBusConnectivity");
    var sentAtUtc = DateTimeOffset.UtcNow;
    var body = JsonSerializer.Serialize(new
    {
        MessageType = "ServiceBusConnectivityTest",
        TestId = testId,
        SentAtUtc = sentAtUtc
    });
    var message = new ServiceBusMessage(body)
    {
        ContentType = "application/json",
        MessageId = "connectivity-" + testId,
        CorrelationId = testId,
        TimeToLive = TimeSpan.FromMinutes(2),
        Subject = "ConnectivityTest"
    };
    message.ApplicationProperties["messageType"] = "ServiceBusConnectivityTest";
    message.ApplicationProperties["testId"] = testId;

    try
    {
        await using var sender = serviceBusClient.CreateSender(queueName);
        await sender.SendMessageAsync(message, cancellationToken);
        logger.LogInformation(
            "Service Bus connectivity test message accepted. TestId={TestId} Queue={Queue} SentAtUtc={SentAtUtc}",
            testId,
            queueName,
            sentAtUtc);
        LogAdminAudit(adminAuditLogger, context, "ServiceBusConnectivityTest", "Sent", testId);
        return Results.Accepted(value: new
        {
            testId,
            queue = queueName,
            sentAtUtc,
            message = "Message accepted by Service Bus. Check the SERVICEBUS app log stream for a receive confirmation."
        });
    }
    catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
    {
        logger.LogError(
            ex,
            "Service Bus connectivity test send failed. TestId={TestId} Queue={Queue}",
            testId,
            queueName);
        LogAdminAudit(adminAuditLogger, context, "ServiceBusConnectivityTest", "Failed", testId);
        return Results.Json(new
        {
            testId,
            queue = queueName,
            error = ex.GetType().Name,
            message = ex.Message
        }, statusCode: StatusCodes.Status502BadGateway);
    }
});

// Synthetic probe diagnostics are admin-only and are never treated as claim history.
app.MapGet("/requests/docmp-probes", async (HttpContext context, DocmpProbeHistoryStore history, CancellationToken cancellationToken) =>
{
    var authorization = RequireProjectPulseAdmin(context, redirectToLogin: false);
    if (authorization is not null) return authorization;
    context.Response.Headers.CacheControl = "no-store";
    try
    {
        return Results.Json(await history.ListAsync(cancellationToken), historyJsonOptions);
    }
    catch (Exception) when (!cancellationToken.IsCancellationRequested)
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/requests/docmp-probes/{id}", async (HttpContext context, string id, DocmpProbeHistoryStore history, CancellationToken cancellationToken) =>
{
    var authorization = RequireProjectPulseAdmin(context, redirectToLogin: false);
    if (authorization is not null) return authorization;
    context.Response.Headers.CacheControl = "no-store";
    try
    {
        var item = await history.GetAsync(id, cancellationToken);
        LogAdminAudit(adminAuditLogger, context, "ReadDocmpSyntheticProbe", item is null ? "NotFound" : "Found");
        return item is null ? Results.NotFound() : Results.Json(item, historyJsonOptions);
    }
    catch (Exception) when (!cancellationToken.IsCancellationRequested)
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/requests/{id}", async (HttpContext context, string id, IRequestHistoryStore store, CancellationToken cancellationToken) =>
{
    var authorization = RequireProjectPulseAdmin(context, redirectToLogin: false);
    if (authorization is not null) return authorization;

    context.Response.Headers.CacheControl = "no-store";
    var item = await store.GetAsync(id, cancellationToken);
    LogAdminAudit(
        adminAuditLogger,
        context,
        "ReadRequestHistoryRecord",
        item is null ? "NotFound" : "Found");
    return item is null
        ? Results.NotFound()
        : Results.Json(item, historyJsonOptions);
});

app.MapGet("/batches.html", (HttpContext context) =>
{
    var authorization = RequireProjectPulseAdmin(context, redirectToLogin: true);
    if (authorization is not null) return authorization;

    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Content-Security-Policy"] =
        "default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'self'; base-uri 'none'; frame-ancestors 'none'";

    var signedInUser = context.Request.Headers["X-MS-CLIENT-PRINCIPAL-NAME"].ToString();
    return Results.Content(
        RuntimeSecurityStatus.AddBanner(
            PollBatchReconciliationPage.HtmlFor(signedInUser, projectPulseBuildVersion, projectPulseEnvironment, projectPulseRoleName), projectPulseRole == ProjectPulseRole.Rta),
        "text/html; charset=utf-8");
});

app.MapGet("/requests.html", (HttpContext context) =>
{
    var authorization = RequireProjectPulseAdmin(context, redirectToLogin: true);
    if (authorization is not null) return authorization;

    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Content-Security-Policy"] =
        "default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'self'; base-uri 'none'; frame-ancestors 'none'";

    var signedInUser = context.Request.Headers["X-MS-CLIENT-PRINCIPAL-NAME"].ToString();
    return Results.Content(
        RuntimeSecurityStatus.AddBanner(
            UiPages.RequestHistoryPageFor(
                signedInUser,
                projectPulseRole == ProjectPulseRole.Rta && RuntimeSecurityStatus.IsSupported,
                projectPulseBuildVersion,
                projectPulseEnvironment,
                projectPulseRoleName), projectPulseRole == ProjectPulseRole.Rta),
        "text/html; charset=utf-8");
});

app.MapGet("/checklist.html", (HttpContext context, ConfigurationChecklist checklist) =>
{
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Content-Security-Policy"] =
        "default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'self'; base-uri 'none'; frame-ancestors 'none'";

    return Results.Content(
        RuntimeSecurityStatus.AddBanner(
            ConfigurationChecklistPage.Render(checklist.Evaluate()), projectPulseRole == ProjectPulseRole.Rta),
        "text/html; charset=utf-8");
});

app.MapGet("/ledger.html", (HttpContext context) =>
{
    var authorization = RequireProjectPulseAdmin(context, redirectToLogin: true);
    if (authorization is not null) return authorization;

    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Content-Security-Policy"] =
        "default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'self'; base-uri 'none'; frame-ancestors 'none'";

    var signedInUser = context.Request.Headers["X-MS-CLIENT-PRINCIPAL-NAME"].ToString();
    return Results.Content(
        RuntimeSecurityStatus.AddBanner(
            LifecycleLedgerPage.HtmlFor(signedInUser, projectPulseBuildVersion, projectPulseEnvironment, projectPulseRoleName), projectPulseRole == ProjectPulseRole.Rta),
        "text/html; charset=utf-8");
});

app.MapGet("/live", () => Results.Ok(new { status = "ok", role = projectPulseRoleName }));

app.Run();

static void LogAdminAudit(
    ILogger logger,
    HttpContext context,
    string action,
    string outcome,
    string? range = null)
{
    var principalId = context.Request.Headers["X-MS-CLIENT-PRINCIPAL-ID"].ToString();
    logger.LogInformation(
        "Admin audit: {Action} {Outcome}; PrincipalId={PrincipalId}; Range={Range}; TraceId={TraceId}",
        action,
        outcome,
        string.IsNullOrWhiteSpace(principalId) ? "unknown" : principalId,
        range ?? "not-applicable",
        context.TraceIdentifier);
}

static bool TryGetRequestHistoryCleanupCutoff(
    string? range,
    DateTimeOffset nowUtc,
    out DateTimeOffset? createdAfterUtc,
    out string rangeLabel)
{
    createdAfterUtc = null;
    switch (range?.Trim().ToLowerInvariant())
    {
        case "all":
            rangeLabel = "all history";
            return true;
        case "24h":
            createdAfterUtc = nowUtc.AddHours(-24);
            rangeLabel = "the last 24 hours";
            return true;
        case "7d":
            createdAfterUtc = nowUtc.AddDays(-7);
            rangeLabel = "the last 7 days";
            return true;
        case "30d":
            createdAfterUtc = nowUtc.AddDays(-30);
            rangeLabel = "the last 30 days";
            return true;
        default:
            rangeLabel = string.Empty;
            return false;
    }
}

static IResult? RequireProjectPulseAdmin(HttpContext context, bool redirectToLogin)
{
    const string requiredRole = "ProjectPulse.Admin";
    var principalHeader = context.Request.Headers["X-MS-CLIENT-PRINCIPAL"].ToString();

    if (string.IsNullOrWhiteSpace(principalHeader))
    {
        if (!redirectToLogin)
        {
            return Results.Unauthorized();
        }

        var returnPath = $"{context.Request.PathBase}{context.Request.Path}{context.Request.QueryString}";
        var loginUrl = "/.auth/login/aad?post_login_redirect_uri=" + Uri.EscapeDataString(returnPath);
        return Results.Redirect(loginUrl);
    }

    try
    {
        var principalJson = Convert.FromBase64String(principalHeader);
        using var principal = JsonDocument.Parse(principalJson);

        if (!principal.RootElement.TryGetProperty("claims", out var claims) ||
            claims.ValueKind != JsonValueKind.Array)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        foreach (var claim in claims.EnumerateArray())
        {
            if (!claim.TryGetProperty("typ", out var type) ||
                !claim.TryGetProperty("val", out var value) ||
                !string.Equals(value.GetString(), requiredRole, StringComparison.Ordinal))
            {
                continue;
            }

            var claimType = type.GetString();
            if (string.Equals(claimType, "roles", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(claimType, "role", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(
                    claimType,
                    "http://schemas.microsoft.com/ws/2008/06/identity/claims/role",
                    StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
        }

        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }
    catch (FormatException)
    {
        return Results.Unauthorized();
    }
    catch (JsonException)
    {
        return Results.Unauthorized();
    }
}


