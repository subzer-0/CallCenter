using System.ComponentModel.DataAnnotations;
using CallCenter.Api.Security;
using CallCenter.Application.Auth;

namespace CallCenter.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/auth").WithTags("Authentication").AllowAnonymous();

        group.MapPost("/register", RegisterAsync)
            .Validates<RegisterRequest>()
            .LimitsAttempts<RegisterRequest>("register", request => request.Username, countsSuccesses: true)
            .WithName("RegisterCustomer")
            .Produces<AuthResult>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/login", LoginAsync)
            .Validates<LoginRequest>()
            .LimitsAttempts<LoginRequest>("login", request => request.Username, countsSuccesses: false)
            .WithName("Login")
            .Produces<AuthResult>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return endpoints;
    }

    private static RouteHandlerBuilder LimitsAttempts<TRequest>(
        this RouteHandlerBuilder builder,
        string action,
        Func<TRequest, string> getUserName,
        bool countsSuccesses) where TRequest : class =>
        builder.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            var address = http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var attempt = http.RequestServices.GetRequiredService<LoginRateLimiter>()
                .Start(action, address, getUserName(context.Arguments.OfType<TRequest>().Single()));
            if (attempt.Wait is not { } wait)
            {
                var result = await next(context);
                if (!countsSuccesses && result is IStatusCodeHttpResult { StatusCode: StatusCodes.Status200OK })
                {
                    attempt.Forgive?.Invoke();
                }

                return result;
            }

            var seconds = Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds));
            http.RequestServices.GetRequiredService<ILogger<LoginRateLimiter>>()
                .LogWarning("Too many sign-in attempts from {ClientAddress}", address);
            http.Response.Headers.RetryAfter = seconds.ToString();
            return Results.Problem(
                $"Too many attempts. Try again in {seconds} seconds.",
                statusCode: StatusCodes.Status429TooManyRequests);
        })
        .ProducesProblem(StatusCodes.Status429TooManyRequests);

    private static async Task<IResult> RegisterAsync(
        RegisterRequest request,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await authService.RegisterCustomerAsync(
                request.Username, request.FullName, request.Password, cancellationToken);
            return Results.Json(result, statusCode: StatusCodes.Status201Created);
        }
        catch (DuplicateUserNameException exception)
        {
            return Results.Problem(exception.Message, statusCode: StatusCodes.Status409Conflict);
        }
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        var result = await authService.LoginAsync(request.Username, request.Password, cancellationToken);
        return result is null
            ? Results.Problem("The username or password is wrong.", statusCode: StatusCodes.Status401Unauthorized)
            : Results.Ok(result);
    }

    // "property:" matters. Without it the attributes land on the constructor parameters, where Validator ignores them.
    public sealed record RegisterRequest(
        [property: Required, RegularExpression("^[a-zA-Z0-9._@-]{3,50}$",
            ErrorMessage = "Use 3 to 50 letters, numbers, dots, dashes, underscores or @.")] string Username,
        [property: Required, StringLength(160, MinimumLength = 2)] string FullName,
        [property: Required, StringLength(200, MinimumLength = 12)] string Password);

    // SQL Server treats some look-alike letters, such as full-width ones, as equal. Each spelling would get its own
    // attempt limit, so sign-in accepts only the characters that a username can have.
    public sealed record LoginRequest(
        [property: Required, StringLength(100), RegularExpression(@"^\s*[a-zA-Z0-9._@-]+\s*$",
            ErrorMessage = "Use only letters, numbers, dots, dashes, underscores or @.")] string Username,
        [property: Required, StringLength(200)] string Password);
}
