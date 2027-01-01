using CallCenter.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace CallCenter.Api.Middleware;

public sealed class ApiExceptionMiddleware(
    RequestDelegate next,
    ILogger<ApiExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (TicketOperationException exception)
        {
            var status = exception.Kind switch
            {
                TicketErrorKind.NotFound => StatusCodes.Status404NotFound,
                TicketErrorKind.Forbidden => StatusCodes.Status403Forbidden,
                TicketErrorKind.Conflict => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest
            };
            logger.LogInformation("Request refused with {StatusCode}: {Reason}", status, exception.Message);
            await WriteProblemAsync(context, status, exception.Message);
        }
        catch (UnauthorizedAccessException exception)
        {
            await WriteProblemAsync(context, StatusCodes.Status401Unauthorized, exception.Message);
        }
        catch (BadHttpRequestException exception)
        {
            await WriteProblemAsync(context, exception.StatusCode, "The request is not valid. Check its values and format.");
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The caller has gone, so there is nobody to answer.
        }
        catch (DbUpdateConcurrencyException)
        {
            await WriteProblemAsync(
                context,
                StatusCodes.Status409Conflict,
                "The record changed while this request was being processed. Refresh and try again.");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unhandled API exception for {Path}", context.Request.Path);
            if (context.Response.HasStarted)
            {
                throw;
            }

            await WriteProblemAsync(context, StatusCodes.Status500InternalServerError, "An unexpected error occurred.");
        }
    }

    private static async Task WriteProblemAsync(HttpContext context, int statusCode, string detail)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        await Results.Problem(
            title: StatusCodes.Status500InternalServerError == statusCode ? detail : "Request failed.",
            detail: detail,
            statusCode: statusCode,
            extensions: new Dictionary<string, object?> { ["traceId"] = context.TraceIdentifier })
            .ExecuteAsync(context);
    }
}