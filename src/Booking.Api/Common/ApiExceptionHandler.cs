using System.Diagnostics;
using Booking.Application.Common;
using Microsoft.AspNetCore.Diagnostics;

namespace Booking.Api.Common;

public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = exception is BadHttpRequestException badRequest
            ? ApiProblems.Create(badRequest.StatusCode, "Invalid request",
                "Check the documented JSON body, identifiers, media type, and timestamp formats.", "Validation")
            : exception is StorageContentionException
                ? ApiProblems.Create(503, "Storage temporarily unavailable", Errors.StorageContention.Message, nameof(ErrorCode.StorageContention))
                : ApiProblems.Create(500, "Unexpected error", "An unexpected technical error occurred.", "UnexpectedError");

        if (problem.Status == 500)
        {
            logger.LogError(exception, "Unhandled HTTP request failure for {Method} {Path}; trace {TraceId}",
                httpContext.Request.Method, httpContext.Request.Path,
                Activity.Current?.Id ?? httpContext.TraceIdentifier);
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        await Results.Problem(problem).ExecuteAsync(httpContext);
        return true;
    }
}
