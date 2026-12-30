using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace Booking.Api.Common;

// Errors always use the documented JSON contract, regardless of the Accept header.
public sealed class JsonProblemDetailsWriter(IOptions<ProblemDetailsOptions> options) : IProblemDetailsWriter
{
    public bool CanWrite(ProblemDetailsContext context) => true;

    public ValueTask WriteAsync(ProblemDetailsContext context)
    {
        var problem = context.ProblemDetails;
        problem.Status ??= context.HttpContext.Response.StatusCode;
        problem.Title ??= ReasonPhrases.GetReasonPhrase(problem.Status.Value);
        problem.Type ??= "about:blank";
        options.Value.CustomizeProblemDetails?.Invoke(context);
        context.HttpContext.Response.StatusCode = problem.Status.Value;
        return new ValueTask(context.HttpContext.Response.WriteAsJsonAsync(problem,
            options: (JsonSerializerOptions?)null, contentType: "application/problem+json",
            cancellationToken: context.HttpContext.RequestAborted));
    }
}
