using System.Diagnostics;
using System.Security.Claims;

namespace CallCenter.Api.Middleware;

/// <summary>
/// Writes one line per request and returns its ID in X-Request-Id, so that an error someone reports can be found
/// in the log. Leaves out query strings, bodies and headers, because they can hold personal data or tokens.
/// </summary>
public sealed class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    public const string HeaderName = "X-Request-Id";

    public async Task InvokeAsync(HttpContext context)
    {
        // Set when the response starts, because the error handler clears any headers set before that.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = context.TraceIdentifier;
            return Task.CompletedTask;
        });

        var started = Stopwatch.GetTimestamp();
        await next(context);

        // Health checks run every few seconds and would bury everything else.
        var level = context.Request.Path.StartsWithSegments("/health") ? LogLevel.Debug : LogLevel.Information;
        logger.Log(
            level,
            "{Method} {Path} answered {StatusCode} in {ElapsedMs} ms for user {UserId} from {ClientAddress} (request {RequestId})",
            context.Request.Method,
            context.Request.Path.Value,
            context.Response.StatusCode,
            (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds,
            context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
            context.Connection.RemoteIpAddress,
            context.TraceIdentifier);
    }
}
