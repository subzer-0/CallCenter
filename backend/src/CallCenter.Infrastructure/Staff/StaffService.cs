using CallCenter.Application.Common;
using CallCenter.Application.Sla;
using CallCenter.Application.Staff;
using CallCenter.Domain.Audit;
using CallCenter.Domain.Tickets;
using CallCenter.Domain.Users;
using CallCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CallCenter.Infrastructure.Staff;

public sealed class StaffService(
    CallCenterDbContext dbContext,
    IPasswordHasher<UserAccount> passwordHasher,
    IOptions<SlaOptions> slaOptions) : IStaffService
{
    public async Task<IReadOnlyList<AgentResult>> ListAgentsAsync(
        ActorContext actor,
        CancellationToken cancellationToken)
    {
        EnsureAdmin(actor);
        var agents = await dbContext.Users.AsNoTracking()
            .Where(user => user.Role == UserRole.Agent)
            .OrderBy(user => user.DisplayName)
            .ThenBy(user => user.Id)
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var warningEnds = now.AddMinutes(slaOptions.Value.WarningBeforeMinutes);
        var workloads = await ActiveTickets()
            .Where(ticket => ticket.AssignedAgentId != null)
            .GroupBy(ticket => ticket.AssignedAgentId!.Value)
            .Select(group => new
            {
                AgentId = group.Key,
                Active = group.Count(),
                Overdue = group.Count(ticket => ticket.IsOverdue || ticket.SlaDueAtUtc <= now),
                Approaching = group.Count(ticket =>
                    !ticket.IsOverdue && ticket.SlaDueAtUtc > now && ticket.SlaDueAtUtc <= warningEnds)
            })
            .ToDictionaryAsync(workload => workload.AgentId, cancellationToken);

        return agents.Select(agent =>
        {
            var workload = workloads.GetValueOrDefault(agent.Id);
            return new AgentResult(
                agent.Id,
                agent.DisplayName,
                agent.UserName,
                agent.DeactivatedAtUtc is null,
                workload?.Active ?? 0,
                workload?.Overdue ?? 0,
                workload?.Approaching ?? 0);
        }).ToArray();
    }

    public async Task<AgentResult> CreateAgentAsync(
        ActorContext actor,
        string userName,
        string displayName,
        string password,
        CancellationToken cancellationToken)
    {
        EnsureAdmin(actor);
        var normalizedUserName = userName.Trim().ToLowerInvariant();
        if (await dbContext.Users.AnyAsync(user => user.UserName == normalizedUserName, cancellationToken))
        {
            throw UserNameTaken();
        }

        var agent = new UserAccount
        {
            UserName = normalizedUserName,
            DisplayName = displayName.Trim(),
            Role = UserRole.Agent
        };
        agent.PasswordHash = passwordHasher.HashPassword(agent, password);
        dbContext.Users.Add(agent);
        AddAudit("User", agent.Id, AuditActions.AgentCreated, null, agent.UserName, actor, DateTime.UtcNow);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (dbContext.Users.AsNoTracking().Any(other => other.UserName == normalizedUserName))
        {
            // Someone took the same name at the same moment, and the unique index stopped this one.
            throw UserNameTaken();
        }

        return new AgentResult(agent.Id, agent.DisplayName, agent.UserName, true, 0, 0, 0);
    }

    public async Task<AgentResult> DeactivateAgentAsync(
        ActorContext actor,
        Guid agentId,
        CancellationToken cancellationToken)
    {
        EnsureAdmin(actor);
        var agent = await LoadAgentAsync(agentId, cancellationToken);
        if (agent.DeactivatedAtUtc is not null)
        {
            throw new TicketOperationException(TicketErrorKind.Conflict, "This agent is already deactivated.");
        }

        var now = DateTime.UtcNow;
        agent.DeactivatedAtUtc = now;
        AddAudit("User", agent.Id, AuditActions.AgentDeactivated,
            $"{agent.UserName}: active", $"{agent.UserName}: deactivated", actor, now);

        // Nobody could work on these any more, so they go back to the queue, in the same save.
        var tickets = await ActiveTickets()
            .Where(ticket => ticket.AssignedAgentId == agent.Id)
            .ToListAsync(cancellationToken);
        foreach (var ticket in tickets)
        {
            ticket.AssignedAgentId = null;
            ticket.UpdatedAtUtc = now;
            AddAudit(nameof(Ticket), ticket.Id, AuditActions.Unassigned, agent.UserName, null, actor, now);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new AgentResult(agent.Id, agent.DisplayName, agent.UserName, false, 0, 0, 0);
    }

    public async Task<AgentResult> ReactivateAgentAsync(
        ActorContext actor,
        Guid agentId,
        CancellationToken cancellationToken)
    {
        EnsureAdmin(actor);
        var agent = await LoadAgentAsync(agentId, cancellationToken);
        if (agent.DeactivatedAtUtc is null)
        {
            throw new TicketOperationException(TicketErrorKind.Conflict, "This agent is already active.");
        }

        agent.DeactivatedAtUtc = null;
        AddAudit("User", agent.Id, AuditActions.AgentReactivated,
            $"{agent.UserName}: deactivated", $"{agent.UserName}: active", actor, DateTime.UtcNow);
        await dbContext.SaveChangesAsync(cancellationToken);
        return (await ListAgentsAsync(actor, cancellationToken)).Single(result => result.Id == agentId);
    }

    public Task<bool> CanUseAccountAsync(Guid userId, CancellationToken cancellationToken) =>
        dbContext.Users.AnyAsync(user => user.Id == userId && user.DeactivatedAtUtc == null, cancellationToken);

    private IQueryable<Ticket> ActiveTickets() => dbContext.Tickets.Where(ticket =>
        ticket.Status != TicketStatus.Resolved && ticket.Status != TicketStatus.Closed);

    private async Task<UserAccount> LoadAgentAsync(Guid agentId, CancellationToken cancellationToken) =>
        await dbContext.Users.SingleOrDefaultAsync(
            user => user.Id == agentId && user.Role == UserRole.Agent, cancellationToken)
        ?? throw new TicketOperationException(TicketErrorKind.NotFound, "Agent was not found.");

    private static TicketOperationException UserNameTaken() =>
        new(TicketErrorKind.Conflict, "That username is already taken.");

    private static void EnsureAdmin(ActorContext actor)
    {
        if (actor.Role != UserRole.Admin)
        {
            throw new TicketOperationException(TicketErrorKind.Forbidden, "Only admins can manage agents.");
        }
    }

    private void AddAudit(
        string entityType,
        Guid entityId,
        string action,
        string? oldValue,
        string? newValue,
        ActorContext actor,
        DateTime now) =>
        dbContext.AuditLogs.Add(new AuditLog
        {
            EntityType = entityType,
            EntityId = entityId.ToString(),
            Action = action,
            PerformedByUserId = actor.UserId,
            PerformedByRole = actor.Role.ToString(),
            OldValue = oldValue,
            NewValue = newValue,
            TimestampUtc = now
        });
}
