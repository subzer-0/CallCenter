using CallCenter.Application.Common;
using CallCenter.Domain.Tickets;

namespace CallCenter.Application.Tickets;

public sealed record TicketListFilter(
    TicketStatus? Status,
    Priority? Priority,
    IssueCategory? Category,
    Guid? AssignedAgentId,
    bool? IsOverdue,
    bool UnassignedOnly,
    int Page,
    int PageSize);

public sealed record CreateTicketCommand(
    string CustomerReference,
    string CustomerPhone,
    IssueCategory Category,
    Priority Priority,
    string Subject,
    string Description);

public sealed record TicketSummary(
    Guid Id,
    string CustomerReference,
    string Subject,
    IssueCategory Category,
    Priority Priority,
    TicketStatus Status,
    Guid? AssignedAgentId,
    string? AssignedAgentName,
    bool IsOverdue,
    bool IsSlaApproaching,
    DateTime SlaDueAtUtc,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record TicketInteractionResult(
    Guid Id,
    Guid CreatedByUserId,
    string CreatedByName,
    InteractionType Type,
    string Note,
    string Outcome,
    int? DurationSeconds,
    DateTime CreatedAtUtc);

public sealed record TicketStatusHistoryResult(
    TicketStatus? OldStatus,
    TicketStatus NewStatus,
    Guid? ChangedByUserId,
    string ChangedByRole,
    DateTime ChangedAtUtc);

public sealed record TicketDetails(
    TicketSummary Summary,
    string Description,
    string CustomerPhone,
    IReadOnlyList<TicketInteractionResult> Interactions,
    IReadOnlyList<TicketStatusHistoryResult> StatusHistory);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public interface ITicketService
{
    Task<PagedResult<TicketSummary>> ListAsync(
        ActorContext actor,
        TicketListFilter filter,
        CancellationToken cancellationToken);

    Task<TicketDetails> GetAsync(ActorContext actor, Guid ticketId, CancellationToken cancellationToken);

    Task<TicketDetails> CreateAsync(
        ActorContext actor,
        CreateTicketCommand command,
        CancellationToken cancellationToken);

    Task<TicketSummary> ClaimAsync(ActorContext actor, Guid ticketId, CancellationToken cancellationToken);

    Task<TicketSummary> AssignAsync(
        ActorContext actor,
        Guid ticketId,
        Guid agentId,
        CancellationToken cancellationToken);

    Task<TicketSummary> ChangeStatusAsync(
        ActorContext actor,
        Guid ticketId,
        TicketStatus status,
        CancellationToken cancellationToken);

    Task<TicketSummary> ReopenAsync(ActorContext actor, Guid ticketId, CancellationToken cancellationToken);

    Task<TicketSummary> ChangePriorityAsync(
        ActorContext actor,
        Guid ticketId,
        Priority priority,
        CancellationToken cancellationToken);

    Task<TicketInteractionResult> AddInteractionAsync(
        ActorContext actor,
        Guid ticketId,
        InteractionType type,
        string note,
        string outcome,
        int? durationSeconds,
        CancellationToken cancellationToken);
}