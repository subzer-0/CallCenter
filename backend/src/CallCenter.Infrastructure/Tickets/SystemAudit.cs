using CallCenter.Domain.Audit;
using CallCenter.Domain.Tickets;

namespace CallCenter.Infrastructure.Tickets;

/// <summary>Audit entries made by the application itself, with no user behind them.</summary>
internal static class SystemAudit
{
    public static AuditLog SlaFlag(Ticket ticket, string action, DateTime now)
    {
        var flag = action == AuditActions.SlaBreached ? nameof(Ticket.IsOverdue) : nameof(Ticket.IsSlaApproaching);
        return new AuditLog
        {
            EntityType = nameof(Ticket),
            EntityId = ticket.Id.ToString(),
            Action = action,
            PerformedByRole = "System",
            OldValue = $"{flag}: false",
            NewValue = $"{flag}: true",
            TimestampUtc = now
        };
    }
}
