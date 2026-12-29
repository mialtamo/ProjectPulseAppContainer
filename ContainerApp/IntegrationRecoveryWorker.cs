using Microsoft.Extensions.Hosting;
using ProjectPulse.Processor.Services;

namespace ProjectPulse.Processor.ContainerApp;

/// <summary>Runs independently of real claims and RTA polling, with one shared probe/alert owner per incident.</summary>
public sealed class IntegrationRecoveryWorker(
    IntegrationOutageState outage,
    IHealthGate healthGate,
    DocmpRecoveryProbe probe,
    IRtaNotificationClient notifications,
    OutboundCircuitBreaker circuitBreaker,
    ILogger<IntegrationRecoveryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var notificationsConfigured = notifications.IsConfigured;
        logger.LogInformation("Integration recovery worker started. Role={Role} NotificationEndpointConfigured={Configured}",
            Environment.GetEnvironmentVariable("PROJECT_PULSE_ROLE") ?? "UNKNOWN", notificationsConfigured);
        if (!notificationsConfigured)
            logger.LogError("This replica cannot send admin notifications: configure RTANotificationsBaseURL and RTANotificationsPath. It will not reserve notification delivery work.");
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
                    lastIncident = state.IncidentId;
                    var work = await outage.TryTakeWorkAsync(stoppingToken, allowNotifications: notificationsConfigured);
                    if (work is not null)
                    {
                        var success = false;
                        try
                        {
                            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                            timeout.CancelAfter(TimeSpan.FromSeconds(75));
                            if (work.IsProbe)
                            {
                                var gateway = await healthGate.CheckApimAsync(timeout.Token);
                                success = gateway.IsHealthy && (!work.Incident.RequiresDocmpProbe && !DocmpRecoveryProbe.Configured ||
                                    await probe.CheckAsync(timeout.Token));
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
                        await outage.CompleteWorkAsync(work, success, stoppingToken);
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

