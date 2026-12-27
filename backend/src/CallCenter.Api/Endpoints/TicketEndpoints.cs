using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CallCenter.Application.Tickets;
using CallCenter.Domain.Tickets;
using CallCenter.Domain.Users;

namespace CallCenter.Api.Endpoints;

public static class TicketEndpoints
{
    public static IEndpointRouteBuilder MapTicketEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var tickets = endpoints.MapGroup("/api/tickets")
            .RequireAuthorization()
            .WithTags("Tickets")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        tickets.MapGet("/", ListAsync).WithName("ListTickets");
        tickets.MapPost("/", CreateAsync).Validates<CreateTicketRequest>().WithName("CreateTicket")
            .Produces<TicketResult>(StatusCodes.Status201Created);

        var ticket = tickets.MapGroup("/{ticketId:guid}")
            .ProducesProblem(StatusCodes.Status404NotFound);
        ticket.MapGet("/", (Guid ticketId, ITicketService service, ClaimsPrincipal user, CancellationToken token) =>
            service.GetAsync(user.GetActor(), ticketId, token)).WithName("GetTicket");
        ticket.MapGet("/history", (Guid ticketId, ITicketService service, ClaimsPrincipal user, CancellationToken token) =>
            service.GetHistoryAsync(user.GetActor(), ticketId, token)).WithName("GetTicketHistory");
        ticket.MapGet("/interactions", (Guid ticketId, ITicketService service, ClaimsPrincipal user, CancellationToken token) =>
            service.GetInteractionsAsync(user.GetActor(), ticketId, token)).WithName("ListTicketInteractions");

        var changes = ticket.MapGroup("").ProducesProblem(StatusCodes.Status409Conflict);
        changes.MapPost("/claim", (Guid ticketId, ITicketService service, ClaimsPrincipal user, CancellationToken token) =>
            service.ClaimAsync(user.GetActor(), ticketId, token)).WithName("ClaimTicket");
        changes.MapPost("/reopen", (Guid ticketId, ITicketService service, ClaimsPrincipal user, CancellationToken token) =>
            service.ReopenAsync(user.GetActor(), ticketId, token)).WithName("ReopenTicket");
        changes.MapPut("/assignee", (Guid ticketId, AssignRequest request, ITicketService service, ClaimsPrincipal user, CancellationToken token) =>
            service.AssignAsync(user.GetActor(), ticketId, request.AgentId!.Value, token))
            .Validates<AssignRequest>().WithName("AssignTicket");
        changes.MapPut("/status", (Guid ticketId, StatusRequest request, ITicketService service, ClaimsPrincipal user, CancellationToken token) =>
            service.ChangeStatusAsync(user.GetActor(), ticketId, request.Status!.Value, token))
            .Validates<StatusRequest>().WithName("ChangeTicketStatus");
        changes.MapPut("/priority", (Guid ticketId, PriorityRequest request, ITicketService service, ClaimsPrincipal user, CancellationToken token) =>
            service.ChangePriorityAsync(user.GetActor(), ticketId, request.Priority!.Value, token))
            .Validates<PriorityRequest>().WithName("ChangeTicketPriority");
        changes.MapPost("/interactions", AddInteractionAsync)
            .Validates<InteractionRequest>().WithName("AddTicketInteraction")
            .Produces<TicketInteractionResult>(StatusCodes.Status201Created);

        var admin = endpoints.MapGroup("/api")
            .RequireAuthorization(policy => policy.RequireRole(nameof(UserRole.Admin)))
            .WithTags("Supervision")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
        admin.MapGet("/agents", (ITicketService service, ClaimsPrincipal user, CancellationToken token) =>
            service.ListAgentsAsync(user.GetActor(), token)).WithName("ListAgents");
        admin.MapGet("/sla/summary", (ITicketService service, ClaimsPrincipal user, CancellationToken token) =>
            service.GetSlaSummaryAsync(user.GetActor(), token)).WithName("GetSlaSummary");

        return endpoints;
    }

    private static Task<PagedResult<TicketResult>> ListAsync(
        ITicketService service,
        ClaimsPrincipal user,
        CancellationToken cancellationToken,
        TicketStatus? status = null,
        Priority? priority = null,
        IssueCategory? category = null,
        Guid? assignedAgentId = null,
        SlaState? sla = null,
        bool unassigned = false,
        int page = 1,
        int pageSize = 25) =>
        service.ListAsync(
            user.GetActor(),
            new TicketListFilter(status, priority, category, assignedAgentId, sla, unassigned, page, pageSize),
            cancellationToken);

    private static async Task<IResult> CreateAsync(
        CreateTicketRequest request,
        ITicketService service,
        ClaimsPrincipal user,
        CancellationToken cancellationToken)
    {
        var ticket = await service.CreateAsync(
            user.GetActor(),
            new CreateTicketCommand(
                request.CustomerReference,
                request.CustomerPhone,
                request.Category!.Value,
                request.Priority!.Value,
                request.Subject,
                request.Description),
            cancellationToken);
        return Results.Created($"/api/tickets/{ticket.Id}", ticket);
    }

    private static async Task<IResult> AddInteractionAsync(
        Guid ticketId,
        InteractionRequest request,
        ITicketService service,
        ClaimsPrincipal user,
        CancellationToken cancellationToken)
    {
        var interaction = await service.AddInteractionAsync(
            user.GetActor(),
            ticketId,
            new AddInteractionCommand(request.Type!.Value, request.Notes, request.Outcome, request.DurationMinutes),
            cancellationToken);
        return Results.Created($"/api/tickets/{ticketId}/interactions", interaction);
    }

    // "property:" matters. Without it the attributes land on the constructor parameters, where Validator ignores them.
    // Values are nullable so that a missing one is reported, not silently read as the first enum member.
    public sealed record CreateTicketRequest(
        [property: StringLength(50)] string? CustomerReference,
        [property: Required, RegularExpression(@"^\s*\+?[0-9 ()-]{7,20}\s*$", ErrorMessage = "Enter a valid phone number.")]
        string CustomerPhone,
        [property: Required] IssueCategory? Category,
        [property: Required] Priority? Priority,
        [property: Required, StringLength(200, MinimumLength = 5)] string Subject,
        [property: Required, StringLength(4000, MinimumLength = 10)] string Description);

    public sealed record AssignRequest([property: Required] Guid? AgentId);

    public sealed record StatusRequest([property: Required] TicketStatus? Status);

    public sealed record PriorityRequest([property: Required] Priority? Priority);

    public sealed record InteractionRequest(
        [property: Required] InteractionType? Type,
        [property: Required, StringLength(4000)] string Notes,
        [property: StringLength(200)] string? Outcome,
        [property: Range(0, 1440)] int? DurationMinutes);
}
