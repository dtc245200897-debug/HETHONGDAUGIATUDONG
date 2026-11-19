using Auction.API.Dtos;
using Auction.API.Exceptions;

namespace Auction.API.Middleware;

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
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            if (context.Response.HasStarted)
            {
                throw;
            }

            var (statusCode, message, minimumAllowedBid) = exception switch
            {
                ApiException apiException =>
                    (apiException.StatusCode, apiException.Message, apiException.MinimumAllowedBid),
                DependencyUnavailableException dependencyException =>
                    (StatusCodes.Status503ServiceUnavailable, dependencyException.Message, (decimal?)null),
                _ => (StatusCodes.Status500InternalServerError, "An unexpected server error occurred.", (decimal?)null)
            };

            if (statusCode >= StatusCodes.Status500InternalServerError)
            {
                logger.LogError(exception, "Request failed with status code {StatusCode}.", statusCode);
            }

            context.Response.StatusCode = statusCode;
            await context.Response.WriteAsJsonAsync(
                new ApiErrorResponse(statusCode, message, minimumAllowedBid),
                context.RequestAborted);
        }
    }
}
