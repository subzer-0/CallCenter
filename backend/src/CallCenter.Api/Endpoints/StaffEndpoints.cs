using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CallCenter.Application.Staff;
using CallCenter.Domain.Users;

namespace CallCenter.Api.Endpoints;

public static class StaffEndpoints
{
    public static IEndpointRouteBuilder MapStaffEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var agents = endpoints.MapGroup("/api/agents")
            .RequireAuthorization(policy => policy.RequireRole(nameof(UserRole.Admin)))
            .WithTags("Staff")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        agents.MapGet("/", (IStaffService service, ClaimsPrincipal user, CancellationToken token) =>
            service.ListAgentsAsync(user.GetActor(), token)).WithName("ListAgents");
        agents.MapPost("/", CreateAsync).Validates<CreateAgentRequest>().WithName("CreateAgent")
            .Produces<AgentResult>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status409Conflict);

        var agent = agents.MapGroup("/{agentId:guid}")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
        agent.MapPost("/deactivate", (Guid agentId, IStaffService service, ClaimsPrincipal user, CancellationToken token) =>
            service.DeactivateAgentAsync(user.GetActor(), agentId, token)).WithName("DeactivateAgent");
        agent.MapPost("/reactivate", (Guid agentId, IStaffService service, ClaimsPrincipal user, CancellationToken token) =>
            service.ReactivateAgentAsync(user.GetActor(), agentId, token)).WithName("ReactivateAgent");

        return endpoints;
    }

    private static async Task<IResult> CreateAsync(
        CreateAgentRequest request,
        IStaffService service,
        ClaimsPrincipal user,
        CancellationToken cancellationToken)
    {
        var agent = await service.CreateAgentAsync(
            user.GetActor(), request.Username, request.FullName, request.Password, cancellationToken);
        return Results.Json(agent, statusCode: StatusCodes.Status201Created);
    }

    // The same rules as customer registration.
    public sealed record CreateAgentRequest(
        [property: Required, RegularExpression("^[a-zA-Z0-9._@-]{3,50}$",
            ErrorMessage = "Use 3 to 50 letters, numbers, dots, dashes, underscores or @.")] string Username,
        [property: Required, StringLength(160, MinimumLength = 2)] string FullName,
        [property: Required, StringLength(200, MinimumLength = 12)] string Password);
}
