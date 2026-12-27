using System.Security.Claims;
using CallCenter.Application.Audit;
using CallCenter.Application.Tickets;
using CallCenter.Domain.Users;

namespace CallCenter.Api.Endpoints;

public static class AuditEndpoints
{
    public static IEndpointRouteBuilder MapAuditEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/audit-logs", ListAsync)
            .RequireAuthorization(policy => policy.RequireRole(nameof(UserRole.Admin)))
            .WithTags("Audit")
            .WithName("ListAuditLogs")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
        return endpoints;
    }

    private static Task<PagedResult<AuditLogItem>> ListAsync(
        IAuditLogService auditLogService,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken,
        string? entityType = null,
        string? entityId = null,
        string? action = null,
        int page = 1,
        int pageSize = 50) =>
        auditLogService.ListAsync(
            principal.GetActor(),
            new AuditLogFilter(entityType, entityId, action, page, pageSize),
            cancellationToken);
}
