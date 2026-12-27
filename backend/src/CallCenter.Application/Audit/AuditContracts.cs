using CallCenter.Application.Common;
using CallCenter.Application.Tickets;

namespace CallCenter.Application.Audit;

public sealed record AuditLogFilter(
    string? EntityType,
    string? EntityId,
    string? Action,
    int Page,
    int PageSize);

public sealed record AuditLogItem(
    Guid Id,
    string EntityType,
    string EntityId,
    string Action,
    Guid? PerformedByUserId,
    string? PerformedByName,
    string PerformedByRole,
    string? OldValue,
    string? NewValue,
    DateTime TimestampUtc);

public interface IAuditLogService
{
    Task<PagedResult<AuditLogItem>> ListAsync(
        ActorContext actor,
        AuditLogFilter filter,
        CancellationToken cancellationToken);
}