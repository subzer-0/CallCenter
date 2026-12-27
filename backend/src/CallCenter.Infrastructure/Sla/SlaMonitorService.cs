using CallCenter.Application.Sla;
using CallCenter.Domain.Audit;
using CallCenter.Domain.Tickets;
using CallCenter.Infrastructure.Persistence;
using CallCenter.Infrastructure.Tickets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CallCenter.Infrastructure.Sla;

public sealed class SlaMonitorService(
    IServiceScopeFactory scopeFactory,
    IOptions<SlaOptions> options,
    ILogger<SlaMonitorService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(30, options.Value.ScanIntervalSeconds));
        using var timer = new PeriodicTimer(interval);

        do
        {
            try
            {
                await UpdateSlaFlagsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "SLA monitor iteration failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>One scan. Public so tests can run it without waiting for the timer.</summary>
    public async Task UpdateSlaFlagsAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CallCenterDbContext>();
        var now = DateTime.UtcNow;
        var approachingAt = now.AddMinutes(options.Value.WarningBeforeMinutes);
        var activeStatuses = new[] { TicketStatus.Open, TicketStatus.InProgress, TicketStatus.Escalated };
        var tickets = await dbContext.Tickets
            .Where(ticket => activeStatuses.Contains(ticket.Status)
                && ((!ticket.IsSlaApproaching && ticket.SlaDueAtUtc > now && ticket.SlaDueAtUtc <= approachingAt)
                    || (!ticket.IsOverdue && ticket.SlaDueAtUtc <= now)))
            .ToListAsync(cancellationToken);

        foreach (var ticket in tickets)
        {
            if (!ticket.IsSlaApproaching && ticket.SlaDueAtUtc > now && ticket.SlaDueAtUtc <= approachingAt)
            {
                ticket.IsSlaApproaching = true;
                dbContext.AuditLogs.Add(SystemAudit.SlaFlag(ticket, AuditActions.SlaApproaching, now));
            }

            if (!ticket.IsOverdue && ticket.SlaDueAtUtc <= now)
            {
                ticket.IsOverdue = true;
                dbContext.AuditLogs.Add(SystemAudit.SlaFlag(ticket, AuditActions.SlaBreached, now));
            }

            ticket.UpdatedAtUtc = now;
        }

        if (tickets.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            logger.LogInformation("SLA monitor updated {TicketCount} tickets.", tickets.Count);
        }
    }
}
