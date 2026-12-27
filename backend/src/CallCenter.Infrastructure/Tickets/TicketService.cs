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
    public async Task<PagedResult<TicketResult>> ListAsync(
        ActorContext actor,
        TicketListFilter filter,
        CancellationToken cancellationToken)
    {
        EnsureDefined(filter.Status);
        EnsureDefined(filter.Priority);
        EnsureDefined(filter.Category);
        EnsureDefined(filter.Sla);

        var query = VisibleTo(actor);
        if (filter.UnassignedOnly)
        {
            if (actor.Role == UserRole.Customer)
            {
                throw new TicketOperationException(TicketErrorKind.Forbidden, "Only staff can view the unassigned queue.");
            }

            query = query.Where(ticket => ticket.AssignedAgentId == null
                && ticket.Status != TicketStatus.Resolved
                && ticket.Status != TicketStatus.Closed);
        }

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

        if (filter.AssignedAgentId is not null)
        {
            query = query.Where(ticket => ticket.AssignedAgentId == filter.AssignedAgentId);
        }

        if (filter.Sla is not null)
        {
            query = InSlaState(query, filter.Sla.Value, DateTime.UtcNow);
        }

        var page = Math.Clamp(filter.Page, 1, 1_000_000);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        var totalCount = await query.CountAsync(cancellationToken);
        var tickets = await query
            .Include(ticket => ticket.Customer)
            .Include(ticket => ticket.AssignedAgent)
            .OrderByDescending(ticket => ticket.CreatedAtUtc)
            .ThenBy(ticket => ticket.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<TicketResult>(
            tickets.Select(ticket => ToResult(ticket, actor)).ToArray(), page, pageSize, totalCount);
    }

    public async Task<TicketResult> GetAsync(ActorContext actor, Guid ticketId, CancellationToken cancellationToken)
    {
        var ticket = await VisibleTo(actor)
            .Include(candidate => candidate.Customer)
            .Include(candidate => candidate.AssignedAgent)
            .SingleOrDefaultAsync(candidate => candidate.Id == ticketId, cancellationToken);
        return ToResult(ticket ?? throw TicketNotFound(), actor);
    }

    public async Task<IReadOnlyList<TicketStatusHistoryResult>> GetHistoryAsync(
        ActorContext actor,
        Guid ticketId,
        CancellationToken cancellationToken)
    {
        await EnsureCanReadAsync(actor, ticketId, cancellationToken);
        return await dbContext.TicketStatusHistory
            .Where(history => history.TicketId == ticketId)
            .OrderBy(history => history.ChangedAtUtc)
            .Select(history => new TicketStatusHistoryResult(history.NewStatus, history.ChangedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TicketInteractionResult>> GetInteractionsAsync(
        ActorContext actor,
        Guid ticketId,
        CancellationToken cancellationToken)
    {
        if (actor.Role == UserRole.Customer)
        {
            throw new TicketOperationException(TicketErrorKind.Forbidden, "Only staff can view the call log.");
        }

        await EnsureCanReadAsync(actor, ticketId, cancellationToken);
        return await dbContext.TicketInteractions
            .Where(interaction => interaction.TicketId == ticketId)
            .OrderByDescending(interaction => interaction.CreatedAtUtc)
            .Select(interaction => new TicketInteractionResult(
                interaction.Id,
                interaction.Type,
                interaction.Note,
                interaction.Outcome,
                interaction.DurationMinutes,
                interaction.CreatedByUser.DisplayName,
                interaction.CreatedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<SlaSummary> GetSlaSummaryAsync(ActorContext actor, CancellationToken cancellationToken)
    {
        EnsureRole(actor, UserRole.Admin);
        var now = DateTime.UtcNow;
        var active = dbContext.Tickets.Where(ticket =>
            ticket.Status != TicketStatus.Resolved && ticket.Status != TicketStatus.Closed);
        return new SlaSummary(
            await active.CountAsync(cancellationToken),
            await InSlaState(active, SlaState.Approaching, now).CountAsync(cancellationToken),
            await InSlaState(active, SlaState.Overdue, now).CountAsync(cancellationToken),
            await active.CountAsync(ticket => ticket.AssignedAgentId == null, cancellationToken));
    }

    public async Task<IReadOnlyList<AgentResult>> ListAgentsAsync(
        ActorContext actor,
        CancellationToken cancellationToken)
    {
        EnsureRole(actor, UserRole.Admin);
        return await dbContext.Users
            .Where(user => user.Role == UserRole.Agent)
            .OrderBy(user => user.DisplayName)
            .Select(user => new AgentResult(user.Id, user.DisplayName))
            .ToListAsync(cancellationToken);
    }

    public async Task<TicketResult> CreateAsync(
        ActorContext actor,
        CreateTicketCommand command,
        CancellationToken cancellationToken)
    {
        EnsureRole(actor, UserRole.Customer);
        EnsureDefined(command.Category);
        EnsureDefined(command.Priority);

        var customer = await dbContext.Users.SingleAsync(user => user.Id == actor.UserId, cancellationToken);
        var now = DateTime.UtcNow;
        var ticket = new Ticket
        {
            CustomerId = customer.Id,
            Customer = customer,
            CustomerReference = TrimToNull(command.CustomerReference),
            CustomerPhone = command.CustomerPhone.Trim(),
            Category = command.Category,
            Priority = command.Priority,
            Subject = command.Subject.Trim(),
            Description = command.Description.Trim(),
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            SlaStartedAtUtc = now,
            SlaDueAtUtc = slaOptions.Value.GetDueAtUtc(command.Priority, now)
        };

        dbContext.Tickets.Add(ticket);
        AddStatusHistory(ticket, null, TicketStatus.Open, actor, now);
        AddAudit(ticket, AuditActions.Created, null, nameof(TicketStatus.Open), actor, now);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToResult(ticket, actor);
    }

    public async Task<TicketResult> ClaimAsync(
        ActorContext actor,
        Guid ticketId,
        CancellationToken cancellationToken)
    {
        EnsureRole(actor, UserRole.Agent);
        var ticket = await LoadTicketAsync(ticketId, cancellationToken);
        EnsureActive(ticket, "claimed");
        if (ticket.AssignedAgentId is not null)
        {
            throw new TicketOperationException(TicketErrorKind.Conflict, "This ticket has already been claimed.");
        }

        var agent = await dbContext.Users.SingleAsync(user => user.Id == actor.UserId, cancellationToken);
        return await SaveAssignmentAsync(ticket, agent, actor, cancellationToken);
    }

    public async Task<TicketResult> AssignAsync(
        ActorContext actor,
        Guid ticketId,
        Guid agentId,
        CancellationToken cancellationToken)
    {
        EnsureRole(actor, UserRole.Admin);
        var ticket = await LoadTicketAsync(ticketId, cancellationToken);
        EnsureActive(ticket, "assigned");
        var agent = await dbContext.Users.SingleOrDefaultAsync(
            user => user.Id == agentId && user.Role == UserRole.Agent,
            cancellationToken)
            ?? throw new TicketOperationException(TicketErrorKind.BadRequest, "The selected assignee is not an agent.");

        return ticket.AssignedAgentId == agent.Id
            ? ToResult(ticket, actor)
            : await SaveAssignmentAsync(ticket, agent, actor, cancellationToken);
    }

    public async Task<TicketResult> ChangeStatusAsync(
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

        var now = DateTime.UtcNow;
        if (status == TicketStatus.Resolved && !ticket.IsOverdue && ticket.SlaDueAtUtc <= now)
        {
            // The monitor skips resolved tickets, so record a breach it has not seen yet.
            ticket.IsOverdue = true;
            dbContext.AuditLogs.Add(SystemAudit.SlaFlag(ticket, AuditActions.SlaBreached, now));
        }

        var oldStatus = ticket.Status;
        ticket.Status = status;
        ticket.UpdatedAtUtc = now;
        AddStatusHistory(ticket, oldStatus, status, actor, now);
        AddAudit(ticket, AuditActions.StatusChanged, oldStatus.ToString(), status.ToString(), actor, now);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToResult(ticket, actor);
    }

    public async Task<TicketResult> ReopenAsync(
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
        ticket.SlaStartedAtUtc = now;
        ticket.SlaDueAtUtc = slaOptions.Value.GetDueAtUtc(ticket.Priority, now);
        ticket.UpdatedAtUtc = now;
        AddStatusHistory(ticket, TicketStatus.Closed, TicketStatus.Open, actor, now);
        AddAudit(ticket, AuditActions.Reopened, nameof(TicketStatus.Closed), nameof(TicketStatus.Open), actor, now);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToResult(ticket, actor);
    }

    public async Task<TicketResult> ChangePriorityAsync(
        ActorContext actor,
        Guid ticketId,
        Priority priority,
        CancellationToken cancellationToken)
    {
        var ticket = await LoadTicketAsync(ticketId, cancellationToken);
        EnsureCanManage(actor, ticket);
        EnsureDefined(priority);
        EnsureActive(ticket, "reprioritised");
        if (ticket.Priority == priority)
        {
            return ToResult(ticket, actor);
        }

        var oldPriority = ticket.Priority;
        if (priority < oldPriority && actor.Role != UserRole.Admin)
        {
            // Otherwise the person the SLA measures could relax it.
            throw new TicketOperationException(TicketErrorKind.Forbidden, "Only an admin can lower the priority.");
        }

        var now = DateTime.UtcNow;
        ticket.Priority = priority;
        ticket.SlaDueAtUtc = slaOptions.Value.GetDueAtUtc(priority, ticket.SlaStartedAtUtc);
        ticket.IsSlaApproaching = false;
        if (ticket.SlaDueAtUtc > now)
        {
            ticket.IsOverdue = false;
        }

        ticket.UpdatedAtUtc = now;
        var action = priority > oldPriority ? AuditActions.PriorityEscalated : AuditActions.PriorityLowered;
        AddAudit(ticket, action, oldPriority.ToString(), priority.ToString(), actor, now);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToResult(ticket, actor);
    }

    public async Task<TicketInteractionResult> AddInteractionAsync(
        ActorContext actor,
        Guid ticketId,
        AddInteractionCommand command,
        CancellationToken cancellationToken)
    {
        var ticket = await LoadTicketAsync(ticketId, cancellationToken);
        EnsureCanManage(actor, ticket);
        EnsureDefined(command.Type);
        if (ticket.Status == TicketStatus.Closed)
        {
            throw new TicketOperationException(TicketErrorKind.Conflict, "Closed tickets cannot be changed.");
        }

        var author = await dbContext.Users.SingleAsync(user => user.Id == actor.UserId, cancellationToken);
        var now = DateTime.UtcNow;
        var interaction = new TicketInteraction
        {
            TicketId = ticket.Id,
            CreatedByUserId = author.Id,
            Type = command.Type,
            Note = command.Notes.Trim(),
            Outcome = TrimToNull(command.Outcome),
            DurationMinutes = command.DurationMinutes,
            CreatedAtUtc = now
        };
        ticket.UpdatedAtUtc = now;
        dbContext.TicketInteractions.Add(interaction);
        AddAudit(ticket, AuditActions.InteractionAdded, null, command.Type.ToString(), actor, now);
        await dbContext.SaveChangesAsync(cancellationToken);
        return new TicketInteractionResult(
            interaction.Id,
            interaction.Type,
            interaction.Note,
            interaction.Outcome,
            interaction.DurationMinutes,
            author.DisplayName,
            now);
    }

    private IQueryable<Ticket> VisibleTo(ActorContext actor)
    {
        var tickets = dbContext.Tickets.AsNoTracking();
        return actor.Role switch
        {
            UserRole.Admin => tickets,
            UserRole.Agent => tickets.Where(ticket =>
                ticket.AssignedAgentId == null || ticket.AssignedAgentId == actor.UserId),
            UserRole.Customer => tickets.Where(ticket => ticket.CustomerId == actor.UserId),
            _ => throw new TicketOperationException(TicketErrorKind.Forbidden, "This account cannot view tickets.")
        };
    }

    /// <summary>The query version of <see cref="SlaOptions.GetState"/>. Keep the two in step.</summary>
    private IQueryable<Ticket> InSlaState(IQueryable<Ticket> tickets, SlaState state, DateTime now)
    {
        if (state == SlaState.Completed)
        {
            return tickets.Where(ticket =>
                ticket.Status == TicketStatus.Resolved || ticket.Status == TicketStatus.Closed);
        }

        var warningEnds = now.AddMinutes(slaOptions.Value.WarningBeforeMinutes);
        var active = tickets.Where(ticket =>
            ticket.Status != TicketStatus.Resolved && ticket.Status != TicketStatus.Closed);
        return state switch
        {
            SlaState.Overdue => active.Where(ticket => ticket.IsOverdue || ticket.SlaDueAtUtc <= now),
            SlaState.Approaching => active.Where(ticket =>
                !ticket.IsOverdue && ticket.SlaDueAtUtc > now && ticket.SlaDueAtUtc <= warningEnds),
            _ => active.Where(ticket => !ticket.IsOverdue && ticket.SlaDueAtUtc > warningEnds)
        };
    }

    private async Task EnsureCanReadAsync(ActorContext actor, Guid ticketId, CancellationToken cancellationToken)
    {
        if (!await VisibleTo(actor).AnyAsync(ticket => ticket.Id == ticketId, cancellationToken))
        {
            throw TicketNotFound();
        }
    }

    private async Task<Ticket> LoadTicketAsync(Guid ticketId, CancellationToken cancellationToken) =>
        await dbContext.Tickets
            .Include(ticket => ticket.Customer)
            .Include(ticket => ticket.AssignedAgent)
            .SingleOrDefaultAsync(ticket => ticket.Id == ticketId, cancellationToken)
        ?? throw TicketNotFound();

    private async Task<TicketResult> SaveAssignmentAsync(
        Ticket ticket,
        UserAccount agent,
        ActorContext actor,
        CancellationToken cancellationToken)
    {
        var previous = ticket.AssignedAgent?.UserName;
        ticket.AssignedAgentId = agent.Id;
        ticket.AssignedAgent = agent;
        ticket.UpdatedAtUtc = DateTime.UtcNow;
        var action = previous is null ? AuditActions.Assigned : AuditActions.Reassigned;
        AddAudit(ticket, action, previous, agent.UserName, actor, ticket.UpdatedAtUtc);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToResult(ticket, actor);
    }

    private static TicketOperationException TicketNotFound() => new(TicketErrorKind.NotFound, "Ticket was not found.");

    private static string? TrimToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool CanManage(ActorContext actor, Ticket ticket) =>
        actor.Role == UserRole.Admin || (actor.Role == UserRole.Agent && ticket.AssignedAgentId == actor.UserId);

    private static void EnsureCanManage(ActorContext actor, Ticket ticket)
    {
        if (!CanManage(actor, ticket))
        {
            // A customer must not learn that someone else's ticket exists.
            throw actor.Role == UserRole.Customer && ticket.CustomerId != actor.UserId
                ? TicketNotFound()
                : new TicketOperationException(
                    TicketErrorKind.Forbidden, "Only the assigned agent or an admin can update this ticket.");
        }
    }

    private static void EnsureActive(Ticket ticket, string action)
    {
        if (ticket.Status is TicketStatus.Resolved or TicketStatus.Closed)
        {
            throw new TicketOperationException(
                TicketErrorKind.Conflict, $"Resolved or closed tickets cannot be {action}.");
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

    /// <summary>
    /// Adds through the DbSet, not ticket.StatusHistory: the ID is already set, so EF would treat
    /// a row found through a loaded ticket as an existing one and try to update it.
    /// </summary>
    private void AddStatusHistory(
        Ticket ticket,
        TicketStatus? oldStatus,
        TicketStatus newStatus,
        ActorContext actor,
        DateTime now) =>
        dbContext.TicketStatusHistory.Add(new TicketStatusHistory
        {
            TicketId = ticket.Id,
            OldStatus = oldStatus,
            NewStatus = newStatus,
            ChangedByUserId = actor.UserId,
            ChangedByRole = actor.Role.ToString(),
            ChangedAtUtc = now
        });

    private void AddAudit(
        Ticket ticket,
        string action,
        string? oldValue,
        string? newValue,
        ActorContext actor,
        DateTime now) =>
        dbContext.AuditLogs.Add(new AuditLog
        {
            EntityType = nameof(Ticket),
            EntityId = ticket.Id.ToString(),
            Action = action,
            PerformedByUserId = actor.UserId,
            PerformedByRole = actor.Role.ToString(),
            OldValue = oldValue,
            NewValue = newValue,
            TimestampUtc = now
        });

    private TicketResult ToResult(Ticket ticket, ActorContext actor) => new(
        ticket.Id,
        $"TKT-{ticket.Number:D5}",
        ticket.Subject,
        ticket.Description,
        ticket.Category,
        ticket.Priority,
        ticket.Status,
        ticket.CustomerId,
        ticket.Customer.DisplayName,
        ticket.CustomerPhone,
        ticket.CustomerReference,
        ticket.AssignedAgentId,
        ticket.AssignedAgent?.DisplayName,
        slaOptions.Value.GetState(ticket, DateTime.UtcNow),
        ticket.SlaDueAtUtc,
        ticket.IsOverdue,
        ticket.CreatedAtUtc,
        ticket.UpdatedAtUtc,
        CanManage(actor, ticket) ? TicketWorkflow.NextStatuses(ticket.Status) : []);
}
