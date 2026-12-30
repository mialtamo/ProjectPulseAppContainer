using Microsoft.Extensions.Hosting;
using ProjectPulse.Processor.Services;

namespace ProjectPulse.Processor.ContainerApp;

/// <summary>Runs independently of real claims and RTA polling, with one shared probe/alert owner per incident.</summary>
public sealed class IntegrationRecoveryWorker(
    IntegrationOutageState outage,
    IHealthGate healthGate,
    DocmpRecoveryProbe probe,
    DocmpProbeHistoryStore probeHistory,
    IRtaNotificationClient notifications,
    OutboundCircuitBreaker circuitBreaker,
    ILogger<IntegrationRecoveryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var notificationsConfigured = notifications.IsConfigured;
        var probeConfiguration = DocmpRecoveryProbe.InspectConfiguration();
        // A deliberately disabled or absent payload can recover a gateway-only outage using GET.
        // Invalid configuration must never silently downgrade a synthetic check to GET.
        var gatewayOnlyFallback = probeConfiguration.Reason is "ProbeDisabled" or "ProbePayloadMissing";
        logger.LogInformation("DOCMP recovery configuration. Enabled={Enabled} PayloadPresent={PayloadPresent} Ready={Ready} Reason={Reason} IntervalSeconds={IntervalSeconds} ExpectedErrorCode={ExpectedErrorCode} ExpectedJsonStatus={ExpectedJsonStatus}",
            probeConfiguration.Enabled, probeConfiguration.PayloadPresent, probeConfiguration.Ready, probeConfiguration.Reason,
            IntegrationOutageState.ProbeSeconds, probeConfiguration.ExpectedErrorCode, probeConfiguration.ExpectedStatus);
        logger.LogInformation("Integration recovery worker started. Role={Role} NotificationEndpointConfigured={Configured} (including required API key)",
            Environment.GetEnvironmentVariable("PROJECT_PULSE_ROLE") ?? "UNKNOWN", notificationsConfigured);
        if (!notificationsConfigured)
            logger.LogError("This replica cannot send admin notifications: configure RTANotificationsBaseURL, RTANotificationsPath and the required x-api-key or RTANotificationsApiKey. See configuration checklist for key reuse policy. It will not reserve notification delivery work.");
        string? lastIncident = null;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var state = await outage.GetAsync(stoppingToken);
                if (state.StorageAvailable && !state.Active && lastIncident is not null)
                {
                    circuitBreaker.RecordSuccess();
                    lastIncident = null;
                }
                if (state.StorageAvailable && state.Active)
                {
                    if (lastIncident != state.IncidentId)
                    {
                        logger.LogWarning("Integration recovery monitoring active. Incident={IncidentId} DOCMPProbeRequired={RequiresDocmpProbe} ProbeReady={ProbeReady}",
                            state.IncidentId, state.RequiresDocmpProbe, probeConfiguration.Ready);
                        if (state.RequiresDocmpProbe && !probeConfiguration.Ready)
                            logger.LogWarning("This replica cannot perform DOCMP recovery probes. Incident={IncidentId} Reason={Reason}. A properly configured replica must verify recovery.",
                                state.IncidentId, probeConfiguration.Reason);
                    }
                    lastIncident = state.IncidentId;
                    var work = await outage.TryTakeWorkAsync(stoppingToken, allowNotifications: notificationsConfigured,
                        allowDocmpProbe: probeConfiguration.Ready, allowGatewayProbe: probeConfiguration.Ready || gatewayOnlyFallback);
                    if (work is not null)
                    {
                        var success = false;
                        DocmpProbeCapture? capture = null;
                        try
                        {
                            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                            timeout.CancelAfter(TimeSpan.FromSeconds(75));
                            if (work.IsProbe)
                            {
                                logger.LogInformation("Integration recovery probe reserved. Incident={IncidentId} DOCMPProbeRequired={RequiresProbe}",
                                    work.Incident.IncidentId, work.Incident.RequiresDocmpProbe);
                                var gateway = await healthGate.CheckApimAsync(timeout.Token);
                                if (!gateway.IsHealthy)
                                {
                                    logger.LogWarning("Integration recovery probe deferred: APIM gateway health is unhealthy. Incident={IncidentId} HttpStatus={StatusCode}",
                                        work.Incident.IncidentId, gateway.StatusCode);
                                    if (probeConfiguration.Ready)
                                        capture = DocmpRecoveryProbe.GatewayUnavailable(gateway.StatusCode);
                                }
                                else if (!work.Incident.RequiresDocmpProbe && gatewayOnlyFallback)
                                    success = true;
                                else
                                {
                                    capture = await probe.CheckAsync(timeout.Token);
                                    success = capture.Attempt.Healthy;
                                }
                            }
                            else
                            {
                                logger.LogInformation("RTA admin notification reserved. Incident={IncidentId}", work.Incident.IncidentId);
                                var source = work.Incident.RequiresDocmpProbe ? "DOCMP" : "APIM";
                                success = await notifications.SendIncidentAsync(source, source + "_UNAVAILABLE",
                                    $"{nameof(IntegrationRecoveryWorker)}.{nameof(ExecuteAsync)}",
                                    "Project Pulse has detected a critical integration failure that is preventing normal request processing. Please investigate the Project Pulse application logs for additional details.",
                                    new Dictionary<string, string>
                                    {
                                        ["INCIDENT_ID"] = work.Incident.IncidentId,
                                        ["OUTAGE_STARTED_UTC"] = work.Incident.StartedUtc.ToString("O")
                                    }, timeout.Token);
                            }
                        }
                        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                        {
                            logger.LogWarning("Integration outage work failed. Probe={IsProbe} ErrorType={ErrorType}", work.IsProbe, ex.GetType().Name);
                        }
                        if (!work.IsProbe && !success)
                            logger.LogWarning("RTA admin notification not accepted. Incident={IncidentId}. Delivery will retry while the incident remains active.", work.Incident.IncidentId);
                        var applied = await outage.CompleteWorkAsync(work, success, stoppingToken);
                        if (capture is not null)
                            await probeHistory.RecordAsync(work.Incident.IncidentId, capture, applied, stoppingToken);
                        if (work.IsProbe)
                            logger.Log(success && applied ? LogLevel.Information : LogLevel.Warning,
                                "Integration recovery probe finished. Incident={IncidentId} Healthy={Healthy} SharedStateUpdated={StateUpdated}",
                                work.Incident.IncidentId, success, applied);
                    }
                }
                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                logger.LogError(ex, "Integration recovery worker error.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }
}


