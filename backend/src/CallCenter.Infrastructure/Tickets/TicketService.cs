using CallCenter.Application.Common;
using CallCenter.Application.Sla;
using CallCenter.Application.Tickets;
using CallCenter.Domain.Audit;
using CallCenter.Domain.Tickets;
using CallCenter.Domain.Users;
using CallCenter.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CallCenter.Infrastructure.Tickets;

public sealed class TicketService(
    CallCenterDbContext dbContext,
    IOptions<SlaOptions> slaOptions) : ITicketService
{
    public async Task<PagedResult<TicketSummary>> ListAsync(
        ActorContext actor,
        TicketListFilter filter,
        CancellationToken cancellationToken)
    {
        EnsureDefined(filter.Status);
        EnsureDefined(filter.Priority);
        EnsureDefined(filter.Category);

        if (filter.UnassignedOnly && actor.Role != UserRole.Agent)
        {
            throw new TicketOperationException(TicketErrorKind.Forbidden, "Only agents can view the unassigned queue.");
        }

        var query = dbContext.Tickets.AsNoTracking().Include(ticket => ticket.AssignedAgent).AsQueryable();
        query = actor.Role switch
        {
            UserRole.Customer => query.Where(ticket => ticket.CustomerId == actor.UserId),
            UserRole.Agent when filter.UnassignedOnly => query.Where(ticket =>
                ticket.AssignedAgentId == null
                && ticket.Status != TicketStatus.Resolved
                && ticket.Status != TicketStatus.Closed),
            UserRole.Agent => query.Where(ticket => ticket.AssignedAgentId == null || ticket.AssignedAgentId == actor.UserId),
            UserRole.Admin => query,
            _ => throw new TicketOperationException(TicketErrorKind.Forbidden, "This account cannot view tickets.")
        };

        if (filter.Status is not null)
        {
            query = query.Where(ticket => ticket.Status == filter.Status);
        }

        if (filter.Priority is not null)
        {
            query = query.Where(ticket => ticket.Priority == filter.Priority);
        }

        if (filter.Category is not null)
        {
            query = query.Where(ticket => ticket.Category == filter.Category);
        }

        if (filter.IsOverdue is not null)
        {
            query = query.Where(ticket => ticket.IsOverdue == filter.IsOverdue);
        }

        if (filter.AssignedAgentId is not null && actor.Role == UserRole.Admin)
        {
            query = query.Where(ticket => ticket.AssignedAgentId == filter.AssignedAgentId);
        }

        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        var totalCount = await query.CountAsync(cancellationToken);
        var tickets = await query
            .OrderBy(ticket => ticket.Status)
            .ThenBy(ticket => ticket.SlaDueAtUtc)
            .ThenByDescending(ticket => ticket.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<TicketSummary>(tickets.Select(ToSummary).ToArray(), page, pageSize, totalCount);
    }

    public async Task<TicketDetails> GetAsync(ActorContext actor, Guid ticketId, CancellationToken cancellationToken)
    {
        var ticket = await LoadTicketAsync(ticketId, cancellationToken);
        EnsureCanRead(actor, ticket);
        return ToDetails(ticket, includeInteractions: actor.Role != UserRole.Customer);
    }

    public async Task<TicketDetails> CreateAsync(
        ActorContext actor,
        CreateTicketCommand command,
        CancellationToken cancellationToken)
    {
        if (actor.Role != UserRole.Customer)
        {
            throw new TicketOperationException(TicketErrorKind.Forbidden, "Only customers can create tickets.");
        }

        EnsureDefined(command.Category);
        EnsureDefined(command.Priority);
        if (string.IsNullOrWhiteSpace(command.CustomerReference)
            || string.IsNullOrWhiteSpace(command.CustomerPhone)
            || string.IsNullOrWhiteSpace(command.Subject)
            || string.IsNullOrWhiteSpace(command.Description))
        {
            throw new TicketOperationException(TicketErrorKind.BadRequest, "Ticket fields cannot be empty.");
        }

        var now = DateTime.UtcNow;
        var ticket = new Ticket
        {
            CustomerId = actor.UserId,
            CustomerReference = command.CustomerReference.Trim(),
            CustomerPhone = command.CustomerPhone.Trim(),
            Category = command.Category,
            Priority = command.Priority,
            Subject = command.Subject.Trim(),
            Description = command.Description.Trim(),
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            SlaDueAtUtc = slaOptions.Value.GetDueAtUtc(command.Priority, now)
        };

        ticket.StatusHistory.Add(new TicketStatusHistory
        {
            TicketId = ticket.Id,
            OldStatus = null,
            NewStatus = TicketStatus.Open,
            ChangedByUserId = actor.UserId,
            ChangedByRole = actor.Role.ToString(),
            ChangedAtUtc = now
        });
        dbContext.Tickets.Add(ticket);
        AddAudit(ticket, "TicketCreated", null, TicketStatus.Open.ToString(), actor, now);
        await dbContext.SaveChangesAsync(cancellationToken);

        ticket.AssignedAgent = null;
        ticket.Interactions = [];
        return ToDetails(ticket, includeInteractions: false);
    }

    public async Task<TicketSummary> ClaimAsync(
        ActorContext actor,
        Guid ticketId,
        CancellationToken cancellationToken)
    {
        EnsureRole(actor, UserRole.Agent);
        var ticket = await LoadTicketAsync(ticketId, cancellationToken);
        if (ticket.AssignedAgentId is not null)
        {
            throw new TicketOperationException(TicketErrorKind.Conflict, "This ticket has already been claimed.");
        }

        if (ticket.Status is TicketStatus.Resolved or TicketStatus.Closed)
        {
            throw new TicketOperationException(TicketErrorKind.Conflict, "Resolved or closed tickets cannot be claimed.");
        }

        var oldValue = "Unassigned";
        ticket.AssignedAgentId = actor.UserId;
        ticket.UpdatedAtUtc = DateTime.UtcNow;
        AddAudit(ticket, "Assigned", oldValue, actor.UserId.ToString(), actor, ticket.UpdatedAtUtc);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToSummary(ticket);
    }

    public async Task<TicketSummary> AssignAsync(
        ActorContext actor,
        Guid ticketId,
        Guid agentId,
        CancellationToken cancellationToken)
    {
        EnsureRole(actor, UserRole.Admin);
        var ticket = await LoadTicketAsync(ticketId, cancellationToken);
        var agent = await dbContext.Users.SingleOrDefaultAsync(
            user => user.Id == agentId && user.Role == UserRole.Agent,
            cancellationToken);
        if (agent is null)
        {
            throw new TicketOperationException(TicketErrorKind.BadRequest, "The selected assignee is not an agent.");
        }

        if (ticket.AssignedAgentId == agent.Id)
        {
            return ToSummary(ticket);
        }

        var oldValue = ticket.AssignedAgentId?.ToString() ?? "Unassigned";
        ticket.AssignedAgentId = agent.Id;
        ticket.AssignedAgent = agent;
        ticket.UpdatedAtUtc = DateTime.UtcNow;
        AddAudit(ticket, oldValue == "Unassigned" ? "Assigned" : "Reassigned", oldValue, agent.Id.ToString(), actor, ticket.UpdatedAtUtc);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToSummary(ticket);
    }

    public async Task<TicketSummary> ChangeStatusAsync(
        ActorContext actor,
        Guid ticketId,
        TicketStatus status,
        CancellationToken cancellationToken)
    {
        var ticket = await LoadTicketAsync(ticketId, cancellationToken);
        EnsureCanManage(actor, ticket);
        EnsureDefined(status);
        if (!TicketWorkflow.CanTransition(ticket.Status, status))
        {
            throw new TicketOperationException(
                TicketErrorKind.Conflict,
                $"Transition from {ticket.Status} to {status} is not allowed. Closed tickets require the admin reopen action.");
        }

        var oldStatus = ticket.Status;
        var now = DateTime.UtcNow;
        ticket.Status = status;
        ticket.UpdatedAtUtc = now;
        AddStatusHistory(ticket, oldStatus, status, actor, now);
        AddAudit(ticket, "StatusChanged", oldStatus.ToString(), status.ToString(), actor, now);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToSummary(ticket);
    }

    public async Task<TicketSummary> ReopenAsync(
        ActorContext actor,
        Guid ticketId,
        CancellationToken cancellationToken)
    {
        EnsureRole(actor, UserRole.Admin);
        var ticket = await LoadTicketAsync(ticketId, cancellationToken);
        if (!TicketWorkflow.CanTransition(ticket.Status, TicketStatus.Open, isAdminReopen: true))
        {
            throw new TicketOperationException(TicketErrorKind.Conflict, "Only closed tickets can be reopened.");
        }

        var now = DateTime.UtcNow;
        ticket.Status = TicketStatus.Open;
        ticket.IsOverdue = false;
        ticket.IsSlaApproaching = false;
        ticket.SlaDueAtUtc = slaOptions.Value.GetDueAtUtc(ticket.Priority, now);
        ticket.UpdatedAtUtc = now;
        AddStatusHistory(ticket, TicketStatus.Closed, TicketStatus.Open, actor, now);
        AddAudit(ticket, "TicketReopened", TicketStatus.Closed.ToString(), TicketStatus.Open.ToString(), actor, now);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToSummary(ticket);
    }

    public async Task<TicketSummary> ChangePriorityAsync(
        ActorContext actor,
        Guid ticketId,
        Priority priority,
        CancellationToken cancellationToken)
    {
        var ticket = await LoadTicketAsync(ticketId, cancellationToken);
        EnsureCanManage(actor, ticket);
        EnsureDefined(priority);
        if (ticket.Priority == priority)
        {
            return ToSummary(ticket);
        }

        var oldPriority = ticket.Priority;
        var now = DateTime.UtcNow;
        ticket.Priority = priority;
        ticket.SlaDueAtUtc = slaOptions.Value.GetDueAtUtc(priority, ticket.CreatedAtUtc);
        ticket.IsSlaApproaching = false;
        ticket.UpdatedAtUtc = now;
        var action = (int)priority > (int)oldPriority ? "PriorityEscalated" : "PriorityChanged";
        AddAudit(ticket, action, oldPriority.ToString(), priority.ToString(), actor, now);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToSummary(ticket);
    }

    public async Task<TicketInteractionResult> AddInteractionAsync(
        ActorContext actor,
        Guid ticketId,
        InteractionType type,
        string note,
        string outcome,
        int? durationSeconds,
        CancellationToken cancellationToken)
    {
        var ticket = await LoadTicketAsync(ticketId, cancellationToken);
        EnsureCanManage(actor, ticket);
        EnsureDefined(type);
        if (string.IsNullOrWhiteSpace(note) || string.IsNullOrWhiteSpace(outcome)
            || (durationSeconds is < 0 or > 86400))
        {
            throw new TicketOperationException(TicketErrorKind.BadRequest, "Interaction note, outcome, and duration are invalid.");
        }

        var now = DateTime.UtcNow;
        var interaction = new TicketInteraction
        {
            TicketId = ticket.Id,
            CreatedByUserId = actor.UserId,
            Type = type,
            Note = note.Trim(),
            Outcome = outcome.Trim(),
            DurationSeconds = durationSeconds,
            CreatedAtUtc = now
        };
        ticket.UpdatedAtUtc = now;
        dbContext.TicketInteractions.Add(interaction);
        AddAudit(ticket, "InteractionAdded", null, type.ToString(), actor, now);
        await dbContext.SaveChangesAsync(cancellationToken);
        var user = await dbContext.Users.AsNoTracking().SingleAsync(user => user.Id == actor.UserId, cancellationToken);
        return new TicketInteractionResult(
            interaction.Id,
            actor.UserId,
            user.DisplayName,
            type,
            interaction.Note,
            interaction.Outcome,
            durationSeconds,
            now);
    }

    private async Task<Ticket> LoadTicketAsync(Guid ticketId, CancellationToken cancellationToken)
    {
        var ticket = await dbContext.Tickets
            .Include(candidate => candidate.AssignedAgent)
            .Include(candidate => candidate.Interactions)
                .ThenInclude(interaction => interaction.CreatedByUser)
            .Include(candidate => candidate.StatusHistory)
            .SingleOrDefaultAsync(candidate => candidate.Id == ticketId, cancellationToken);

        return ticket ?? throw new TicketOperationException(TicketErrorKind.NotFound, "Ticket was not found.");
    }

    private static void EnsureCanRead(ActorContext actor, Ticket ticket)
    {
        var allowed = actor.Role switch
        {
            UserRole.Admin => true,
            UserRole.Customer => ticket.CustomerId == actor.UserId,
            UserRole.Agent => ticket.AssignedAgentId is null || ticket.AssignedAgentId == actor.UserId,
            _ => false
        };

        if (!allowed)
        {
            throw new TicketOperationException(TicketErrorKind.NotFound, "Ticket was not found.");
        }
    }

    private static void EnsureCanManage(ActorContext actor, Ticket ticket)
    {
        if (actor.Role == UserRole.Admin)
        {
            return;
        }

        if (actor.Role != UserRole.Agent || ticket.AssignedAgentId != actor.UserId)
        {
            throw new TicketOperationException(TicketErrorKind.Forbidden, "Only the assigned agent or an admin can update this ticket.");
        }
    }

    private static void EnsureRole(ActorContext actor, UserRole role)
    {
        if (actor.Role != role)
        {
            throw new TicketOperationException(TicketErrorKind.Forbidden, $"This action requires the {role} role.");
        }
    }

    private static void EnsureDefined<TEnum>(TEnum? value) where TEnum : struct, Enum
    {
        if (value is not null && !Enum.IsDefined(value.Value))
        {
            throw new TicketOperationException(TicketErrorKind.BadRequest, $"Invalid {typeof(TEnum).Name} value.");
        }
    }

    private static void EnsureDefined<TEnum>(TEnum value) where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new TicketOperationException(TicketErrorKind.BadRequest, $"Invalid {typeof(TEnum).Name} value.");
        }
    }

    private static void AddStatusHistory(
        Ticket ticket,
        TicketStatus oldStatus,
        TicketStatus newStatus,
        ActorContext actor,
        DateTime now)
    {
        ticket.StatusHistory.Add(new TicketStatusHistory
        {
            TicketId = ticket.Id,
            OldStatus = oldStatus,
            NewStatus = newStatus,
            ChangedByUserId = actor.UserId,
            ChangedByRole = actor.Role.ToString(),
            ChangedAtUtc = now
        });
    }

    private void AddAudit(
        Ticket ticket,
        string action,
        string? oldValue,
        string? newValue,
        ActorContext actor,
        DateTime now)
    {
        dbContext.AuditLogs.Add(new AuditLog
        {
            EntityType = "Ticket",
            EntityId = ticket.Id.ToString(),
            Action = action,
            PerformedByUserId = actor.UserId,
            PerformedByRole = actor.Role.ToString(),
            OldValue = oldValue,
            NewValue = newValue,
            TimestampUtc = now
        });
    }

    private static TicketSummary ToSummary(Ticket ticket) => new(
        ticket.Id,
        ticket.CustomerReference,
        ticket.Subject,
        ticket.Category,
        ticket.Priority,
        ticket.Status,
        ticket.AssignedAgentId,
        ticket.AssignedAgent?.DisplayName,
        ticket.IsOverdue,
        ticket.IsSlaApproaching,
        ticket.SlaDueAtUtc,
        ticket.CreatedAtUtc,
        ticket.UpdatedAtUtc);

    private static TicketDetails ToDetails(Ticket ticket, bool includeInteractions) => new(
        ToSummary(ticket),
        ticket.Description,
        ticket.CustomerPhone,
        includeInteractions
            ? ticket.Interactions.OrderBy(interaction => interaction.CreatedAtUtc)
            .Select(interaction => new TicketInteractionResult(
                interaction.Id,
                interaction.CreatedByUserId,
                interaction.CreatedByUser.DisplayName,
                interaction.Type,
                interaction.Note,
                interaction.Outcome,
                interaction.DurationSeconds,
                interaction.CreatedAtUtc))
            .ToArray()
            : Array.Empty<TicketInteractionResult>(),
        ticket.StatusHistory.OrderBy(history => history.ChangedAtUtc)
            .Select(history => new TicketStatusHistoryResult(
                history.OldStatus,
                history.NewStatus,
                history.ChangedByUserId,
                history.ChangedByRole,
                history.ChangedAtUtc))
            .ToArray());
}