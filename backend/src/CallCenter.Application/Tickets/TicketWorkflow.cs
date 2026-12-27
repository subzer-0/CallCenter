using CallCenter.Domain.Tickets;

namespace CallCenter.Application.Tickets;

public static class TicketWorkflow
{
    public static bool CanTransition(TicketStatus current, TicketStatus next, bool isAdminReopen = false)
    {
        if (current == TicketStatus.Closed)
        {
            return isAdminReopen && next == TicketStatus.Open;
        }

        return (current, next) switch
        {
            (TicketStatus.Open, TicketStatus.InProgress) => true,
            (TicketStatus.InProgress, TicketStatus.Escalated or TicketStatus.Resolved) => true,
            (TicketStatus.Escalated, TicketStatus.InProgress or TicketStatus.Resolved) => true,
            (TicketStatus.Resolved, TicketStatus.Closed) => true,
            _ => false
        };
    }
}