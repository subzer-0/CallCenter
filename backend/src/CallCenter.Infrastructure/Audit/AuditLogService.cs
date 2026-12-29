using CallCenter.Application.Audit;
using CallCenter.Application.Common;
using CallCenter.Application.Tickets;
using CallCenter.Domain.Users;
using CallCenter.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CallCenter.Infrastructure.Audit;

public sealed class AuditLogService(CallCenterDbContext dbContext) : IAuditLogService
{
    public async Task<PagedResult<AuditLogItem>> ListAsync(
        ActorContext actor,
        AuditLogFilter filter,
        CancellationToken cancellationToken)
    {
        if (actor.Role != UserRole.Admin)
        {
            throw new TicketOperationException(TicketErrorKind.Forbidden, "Only admins can view audit logs.");
        }

        var query = dbContext.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(filter.EntityType))
        {
            query = query.Where(log => log.EntityType == filter.EntityType);
        }

        if (!string.IsNullOrWhiteSpace(filter.EntityId))
        {
            query = query.Where(log => log.EntityId == filter.EntityId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Action))
        {
            query = query.Where(log => log.Action == filter.Action);
        }

        var page = Math.Clamp(filter.Page, 1, 1_000_000);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(log => log.TimestampUtc)
            .ThenBy(log => log.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(log => new AuditLogItem(
                log.Id,
                log.EntityType,
                log.EntityId,
                log.Action,
                log.PerformedByUserId,
                dbContext.Users
                    .Where(user => user.Id == log.PerformedByUserId)
                    .Select(user => user.DisplayName)
                    .FirstOrDefault(),
                log.PerformedByRole,
                log.OldValue,
                log.NewValue,
                log.TimestampUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<AuditLogItem>(items, page, pageSize, totalCount);
    }
}