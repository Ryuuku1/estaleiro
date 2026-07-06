using Estaleiro.Application;
using Estaleiro.Domain.Scheduling;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Estaleiro.Api.ErrorHandling;

/// <summary>
/// Maps domain/application exceptions to RFC 9457 ProblemDetails: <see cref="ApplicationRuleException"/>
/// to its own status + machine-readable <c>code</c>, <see cref="CircularDependencyException"/> to 409
/// with the offending <c>cycle</c> path, and everything else to a leak-free 500.
/// </summary>
public sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService, ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title, extensions) = Classify(exception);

        if (status == StatusCodes.Status500InternalServerError)
        {
            LogUnhandledException(logger, exception, httpContext.Request.Method, httpContext.Request.Path);
        }

        httpContext.Response.StatusCode = status;
        var problemDetails = new ProblemDetails
        {
            Status = status,
            Title = title,
        };
        foreach (var (key, value) in extensions)
        {
            problemDetails.Extensions[key] = value;
        }

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problemDetails,
        });
    }

    private static (int Status, string Title, IReadOnlyDictionary<string, object?> Extensions) Classify(
        Exception exception) => exception switch
    {
        ApplicationRuleException rule => (
            rule.StatusCode,
            rule.Message,
            new Dictionary<string, object?> { ["code"] = rule.Code }),
        CircularDependencyException cycle => (
            StatusCodes.Status409Conflict,
            cycle.Message.Length > 0 ? cycle.Message : "The dependency structure is circular.",
            new Dictionary<string, object?> { ["code"] = "CIRCULAR_DEPENDENCY", ["cycle"] = cycle.CyclePath }),
        _ => (
            StatusCodes.Status500InternalServerError,
            "An unexpected error occurred.",
            new Dictionary<string, object?>()),
    };

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception for {Method} {Path}.")]
    private static partial void LogUnhandledException(ILogger logger, Exception exception, string method, string path);
}
