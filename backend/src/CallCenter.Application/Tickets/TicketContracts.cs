using CallCenter.Application.Common;
using CallCenter.Domain.Tickets;

namespace CallCenter.Application.Tickets;

public sealed record TicketListFilter(
    TicketStatus? Status = null,
    Priority? Priority = null,
    IssueCategory? Category = null,
    Guid? AssignedAgentId = null,
    SlaState? Sla = null,
    bool UnassignedOnly = false,
    int Page = 1,
    int PageSize = 25);

public sealed record CreateTicketCommand(
    string? CustomerReference,
    string CustomerPhone,
    IssueCategory Category,
    Priority Priority,
    string Subject,
    string Description);

public sealed record AddInteractionCommand(InteractionType Type, string Notes, string? Outcome, int? DurationMinutes);

public sealed record TicketResult(
    Guid Id,
    string Reference,
    string Subject,
    string Description,
    IssueCategory Category,
    Priority Priority,
    TicketStatus Status,
    Guid CustomerId,
    string CustomerName,
    string CustomerPhone,
    string? CustomerReference,
    Guid? AssignedAgentId,
    string? AssignedAgentName,
    SlaState SlaState,
    DateTime SlaDeadlineUtc,
    bool IsOverdue,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    IReadOnlyList<TicketStatus> AllowedStatuses);

public sealed record TicketInteractionResult(
    Guid Id,
    InteractionType Type,
    string Notes,
    string? Outcome,
    int? DurationMinutes,
    string AgentName,
    DateTime CreatedAtUtc);

public sealed record TicketStatusHistoryResult(TicketStatus Status, DateTime ChangedAtUtc);

public sealed record SlaSummary(int Active, int Approaching, int Overdue, int Unassigned);

public sealed record AgentResult(Guid Id, string FullName);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public interface ITicketService
{
    Task<PagedResult<TicketResult>> ListAsync(ActorContext actor, TicketListFilter filter, CancellationToken cancellationToken);
    Task<TicketResult> GetAsync(ActorContext actor, Guid ticketId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TicketStatusHistoryResult>> GetHistoryAsync(ActorContext actor, Guid ticketId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TicketInteractionResult>> GetInteractionsAsync(ActorContext actor, Guid ticketId, CancellationToken cancellationToken);
    Task<SlaSummary> GetSlaSummaryAsync(ActorContext actor, CancellationToken cancellationToken);
    Task<IReadOnlyList<AgentResult>> ListAgentsAsync(ActorContext actor, CancellationToken cancellationToken);
    Task<TicketResult> CreateAsync(ActorContext actor, CreateTicketCommand command, CancellationToken cancellationToken);
    Task<TicketResult> ClaimAsync(ActorContext actor, Guid ticketId, CancellationToken cancellationToken);
    Task<TicketResult> AssignAsync(ActorContext actor, Guid ticketId, Guid agentId, CancellationToken cancellationToken);
    Task<TicketResult> ChangeStatusAsync(ActorContext actor, Guid ticketId, TicketStatus status, CancellationToken cancellationToken);
    Task<TicketResult> ReopenAsync(ActorContext actor, Guid ticketId, CancellationToken cancellationToken);
    Task<TicketResult> ChangePriorityAsync(ActorContext actor, Guid ticketId, Priority priority, CancellationToken cancellationToken);
    Task<TicketInteractionResult> AddInteractionAsync(ActorContext actor, Guid ticketId, AddInteractionCommand command, CancellationToken cancellationToken);
}
