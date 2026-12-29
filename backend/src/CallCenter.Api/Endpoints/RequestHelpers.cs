using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CallCenter.Application.Common;
using CallCenter.Domain.Users;

namespace CallCenter.Api.Endpoints;

internal static class RequestHelpers
{
    public static ActorContext GetActor(this ClaimsPrincipal principal)
    {
        if (!Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            || !Enum.TryParse<UserRole>(principal.FindFirstValue(ClaimTypes.Role), out var role))
        {
            throw new UnauthorizedAccessException("The access token is missing required identity claims.");
        }

        return new ActorContext(userId, role);
    }

    /// <summary>Checks the body against its validation attributes and returns 400 with field errors.</summary>
    public static RouteHandlerBuilder Validates<TRequest>(this RouteHandlerBuilder builder) where TRequest : class =>
        builder.AddEndpointFilter(async (context, next) =>
        {
            // Outside Development, filters still run when the body is empty or null, and the argument is then null.
            var request = context.Arguments.OfType<TRequest>().SingleOrDefault();
            if (request is null)
            {
                return Results.Problem("A request body is required.", statusCode: StatusCodes.Status400BadRequest);
            }

            var results = new List<ValidationResult>();
            if (Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true))
            {
                return await next(context);
            }

            return Results.ValidationProblem(results
                .SelectMany(result => result.MemberNames.Select(member => (member, result.ErrorMessage)))
                .GroupBy(error => error.member)
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(error => error.ErrorMessage ?? "Invalid value.").ToArray()));
        })
        .ProducesValidationProblem();
}
