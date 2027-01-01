using CallCenter.Application.Common;

namespace CallCenter.Application.Staff;

/// <summary>An agent and the unfinished tickets they hold. Overdue and Approaching are part of ActiveTickets.</summary>
public sealed record AgentResult(
    Guid Id,
    string FullName,
    string Username,
    bool IsActive,
    int ActiveTickets,
    int Overdue,
    int Approaching);

public interface IStaffService
{
    Task<IReadOnlyList<AgentResult>> ListAgentsAsync(ActorContext actor, CancellationToken cancellationToken);
    Task<AgentResult> CreateAgentAsync(ActorContext actor, string userName, string displayName, string password, CancellationToken cancellationToken);
    Task<AgentResult> DeactivateAgentAsync(ActorContext actor, Guid agentId, CancellationToken cancellationToken);
    Task<AgentResult> ReactivateAgentAsync(ActorContext actor, Guid agentId, CancellationToken cancellationToken);

    /// <summary>False once an account is deactivated or gone, so that tokens issued earlier stop working.</summary>
    Task<bool> CanUseAccountAsync(Guid userId, CancellationToken cancellationToken);
}
