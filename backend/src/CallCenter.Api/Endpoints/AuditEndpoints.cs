using System.Security.Claims;
using CallCenter.Application.Audit;
using CallCenter.Application.Common;
using CallCenter.Application.Tickets;
using CallCenter.Domain.Users;
using Microsoft.AspNetCore.Mvc;

namespace CallCenter.Api.Endpoints;

public static class AuditEndpoints
{
    public static IEndpointRouteBuilder MapAuditEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/audit-logs", ListAsync)
            .RequireAuthorization(policy => policy.RequireRole(nameof(UserRole.Admin)))
            .WithTags("Audit")
            .WithName("ListAuditLogs");
        return endpoints;
    }

    private static Task<PagedResult<AuditLogItem>> ListAsync(
        [AsParameters] AuditLogListRequest request,
        IAuditLogService auditLogService,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var role = principal.FindFirstValue(ClaimTypes.Role);
        if (!Guid.TryParse(userId, out var parsedUserId)
            || !Enum.TryParse<UserRole>(role, out var parsedRole))
        {
            throw new UnauthorizedAccessException("The access token is missing required identity claims.");
        }

        return auditLogService.ListAsync(
            new ActorContext(parsedUserId, parsedRole),
            new AuditLogFilter(request.EntityType, request.EntityId, request.Action, request.Page, request.PageSize),
            cancellationToken);
    }

    public sealed class AuditLogListRequest
    {
        public string? EntityType { get; set; }
        public string? EntityId { get; set; }
        public string? Action { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 50;
    }
}