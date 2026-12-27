using CallCenter.Domain.Tickets;

namespace CallCenter.Application.Tickets;

public static class TicketWorkflow
{
    /// <summary>Closed has no next status: only the separate admin reopen action leaves it.</summary>
    public static IReadOnlyList<TicketStatus> NextStatuses(TicketStatus current) => current switch
    {
        TicketStatus.Open => [TicketStatus.InProgress],
        TicketStatus.InProgress => [TicketStatus.Escalated, TicketStatus.Resolved],
        TicketStatus.Escalated => [TicketStatus.InProgress, TicketStatus.Resolved],
        TicketStatus.Resolved => [TicketStatus.Closed],
        _ => []
    };

    public static bool CanTransition(TicketStatus current, TicketStatus next, bool isAdminReopen = false) =>
        isAdminReopen
            ? current == TicketStatus.Closed && next == TicketStatus.Open
            : NextStatuses(current).Contains(next);
}
