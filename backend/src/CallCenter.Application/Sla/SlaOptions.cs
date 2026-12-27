using CallCenter.Domain.Tickets;

namespace CallCenter.Application.Sla;

public sealed class SlaOptions
{
    public int ScanIntervalSeconds { get; set; } = 120;
    public int WarningBeforeMinutes { get; set; } = 15;
    public int CriticalHours { get; set; } = 1;
    public int HighHours { get; set; } = 4;
    public int MediumHours { get; set; } = 24;
    public int LowHours { get; set; } = 72;

    public DateTime GetDueAtUtc(Priority priority, DateTime startedAtUtc)
    {
        var hours = priority switch
        {
            Priority.Critical => CriticalHours,
            Priority.High => HighHours,
            Priority.Medium => MediumHours,
            _ => LowHours
        };

        return startedAtUtc.AddHours(hours);
    }

    public SlaState GetState(Ticket ticket, DateTime now)
    {
        if (ticket.Status is TicketStatus.Resolved or TicketStatus.Closed)
        {
            return SlaState.Completed;
        }

        if (ticket.IsOverdue || ticket.SlaDueAtUtc <= now)
        {
            return SlaState.Overdue;
        }

        return ticket.SlaDueAtUtc <= now.AddMinutes(WarningBeforeMinutes) ? SlaState.Approaching : SlaState.OnTrack;
    }
}
