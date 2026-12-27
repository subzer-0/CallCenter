using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CallCenter.Application.Common;
using CallCenter.Application.Tickets;
using CallCenter.Domain.Tickets;
using CallCenter.Domain.Users;
using Microsoft.AspNetCore.Mvc;

namespace CallCenter.Api.Endpoints;

public static class TicketEndpoints
{
    public static IEndpointRouteBuilder MapTicketEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/tickets")
            .RequireAuthorization()
            .WithTags("Tickets");

        group.MapGet("/", ListAsync).WithName("ListTickets");
        group.MapGet("/unassigned", ListUnassignedAsync).WithName("ListUnassignedTickets");
        group.MapPost("/", CreateAsync).WithName("CreateTicket");
        group.MapGet("/{ticketId:guid}", GetAsync).WithName("GetTicket");
        group.MapPost("/{ticketId:guid}/claim", ClaimAsync).WithName("ClaimTicket");
        group.MapPost("/{ticketId:guid}/assign", AssignAsync).WithName("AssignTicket");
        group.MapPost("/{ticketId:guid}/status", ChangeStatusAsync).WithName("ChangeTicketStatus");
        group.MapPost("/{ticketId:guid}/reopen", ReopenAsync).WithName("ReopenTicket");
        group.MapPost("/{ticketId:guid}/priority", ChangePriorityAsync).WithName("ChangeTicketPriority");
        group.MapPost("/{ticketId:guid}/interactions", AddInteractionAsync).WithName("AddTicketInteraction");

        return endpoints;
    }

    private static Task<PagedResult<TicketSummary>> ListAsync(
        [AsParameters] TicketListRequest request,
        ITicketService ticketService,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken) =>
        ticketService.ListAsync(GetActor(principal), new TicketListFilter(
            request.Status,
            request.Priority,
            request.Category,
            request.AssignedAgentId,
            request.IsOverdue,
            request.UnassignedOnly,
            request.Page,
            request.PageSize), cancellationToken);

    private static Task<PagedResult<TicketSummary>> ListUnassignedAsync(
        ITicketService ticketService,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken) =>
        ticketService.ListAsync(GetActor(principal), new TicketListFilter(
            null, null, null, null, null, true, 1, 100), cancellationToken);

    private static async Task<IResult> CreateAsync(
        CreateTicketRequest request,
        ITicketService ticketService,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var ticket = await ticketService.CreateAsync(
            GetActor(principal),
            new CreateTicketCommand(
                request.CustomerReference,
                request.CustomerPhone,
                request.Category,
                request.Priority,
                request.Subject,
                request.Description),
            cancellationToken);
        return Results.Created($"/api/tickets/{ticket.Summary.Id}", ticket);
    }

    private static Task<TicketDetails> GetAsync(
        Guid ticketId,
        ITicketService ticketService,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken) =>
        ticketService.GetAsync(GetActor(principal), ticketId, cancellationToken);

    private static async Task<IResult> ClaimAsync(
        Guid ticketId,
        ITicketService ticketService,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken) =>
        Results.Ok(await ticketService.ClaimAsync(GetActor(principal), ticketId, cancellationToken));

    private static async Task<IResult> AssignAsync(
        Guid ticketId,
        AssignTicketRequest request,
        ITicketService ticketService,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        return Results.Ok(await ticketService.AssignAsync(
            GetActor(principal), ticketId, request.AgentId, cancellationToken));
    }

    private static async Task<IResult> ChangeStatusAsync(
        Guid ticketId,
        ChangeStatusRequest request,
        ITicketService ticketService,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        return Results.Ok(await ticketService.ChangeStatusAsync(
            GetActor(principal), ticketId, request.Status, cancellationToken));
    }

    private static async Task<IResult> ReopenAsync(
        Guid ticketId,
        ITicketService ticketService,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken) =>
        Results.Ok(await ticketService.ReopenAsync(GetActor(principal), ticketId, cancellationToken));

    private static async Task<IResult> ChangePriorityAsync(
        Guid ticketId,
        ChangePriorityRequest request,
        ITicketService ticketService,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        return Results.Ok(await ticketService.ChangePriorityAsync(
            GetActor(principal), ticketId, request.Priority, cancellationToken));
    }

    private static async Task<IResult> AddInteractionAsync(
        Guid ticketId,
        AddInteractionRequest request,
        ITicketService ticketService,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var result = await ticketService.AddInteractionAsync(
            GetActor(principal),
            ticketId,
            request.Type,
            request.Note,
            request.Outcome,
            request.DurationSeconds,
            cancellationToken);
        return Results.Created($"/api/tickets/{ticketId}/interactions/{result.Id}", result);
    }

    private static ActorContext GetActor(ClaimsPrincipal principal)
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var role = principal.FindFirstValue(ClaimTypes.Role);
        if (!Guid.TryParse(userId, out var parsedUserId)
            || !Enum.TryParse<UserRole>(role, ignoreCase: false, out var parsedRole))
        {
            throw new UnauthorizedAccessException("The access token is missing required identity claims.");
        }

        return new ActorContext(parsedUserId, parsedRole);
    }

    private static Dictionary<string, string[]> Validate(object request)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        return results
            .SelectMany(result => result.MemberNames.Select(member => (member, result.ErrorMessage)))
            .GroupBy(error => error.member)
            .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage ?? "Invalid value.").ToArray());
    }

    public sealed class TicketListRequest
    {
        public TicketStatus? Status { get; set; }
        public Priority? Priority { get; set; }
        public IssueCategory? Category { get; set; }
        public Guid? AssignedAgentId { get; set; }
        public bool? IsOverdue { get; set; }
        public bool UnassignedOnly { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 25;
    }

    public sealed record CreateTicketRequest(
        [Required, StringLength(100)] string CustomerReference,
        [Required, Phone, StringLength(40)] string CustomerPhone,
        IssueCategory Category,
        Priority Priority,
        [Required, StringLength(200, MinimumLength = 3)] string Subject,
        [Required, StringLength(4000, MinimumLength = 5)] string Description);

    public sealed record AssignTicketRequest([Required] Guid AgentId);
    public sealed record ChangeStatusRequest([Required] TicketStatus Status);
    public sealed record ChangePriorityRequest([Required] Priority Priority);

    public sealed record AddInteractionRequest(
        [Required] InteractionType Type,
        [Required, StringLength(4000, MinimumLength = 1)] string Note,
        [Required, StringLength(500, MinimumLength = 1)] string Outcome,
        [Range(0, 86400)] int? DurationSeconds);
}