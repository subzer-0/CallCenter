using System.ComponentModel.DataAnnotations;
using CallCenter.Application.Auth;

namespace CallCenter.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/auth").WithTags("Authentication");

        group.MapPost("/register", async Task<IResult> (
            RegisterRequest request,
            IAuthService authService,
            CancellationToken cancellationToken) =>
        {
            var errors = Validate(request);
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            try
            {
                var result = await authService.RegisterCustomerAsync(
                    request.UserName,
                    request.DisplayName,
                    request.Password,
                    cancellationToken);
                return Results.Created("/api/auth/me", result);
            }
            catch (DuplicateUserNameException)
            {
                return Results.Conflict(new { error = "That user name is already registered." });
            }
        })
        .AllowAnonymous()
        .WithName("RegisterCustomer");

        group.MapPost("/login", async Task<IResult> (
            LoginRequest request,
            IAuthService authService,
            CancellationToken cancellationToken) =>
        {
            var errors = Validate(request);
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var result = await authService.LoginAsync(request.UserName, request.Password, cancellationToken);
            return result is null ? Results.Unauthorized() : Results.Ok(result);
        })
        .AllowAnonymous()
        .WithName("Login");

        return endpoints;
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

    public sealed record RegisterRequest(
        [Required, StringLength(100, MinimumLength = 3)] string UserName,
        [Required, StringLength(160, MinimumLength = 2)] string DisplayName,
        [Required, MinLength(12), StringLength(200)] string Password);

    public sealed record LoginRequest(
        [Required, StringLength(100, MinimumLength = 3)] string UserName,
        [Required, StringLength(200)] string Password);
}