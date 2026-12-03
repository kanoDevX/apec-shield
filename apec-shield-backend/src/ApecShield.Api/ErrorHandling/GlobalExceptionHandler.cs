using ApecShield.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ApecShield.Api.ErrorHandling;

/// <summary>
/// Converts unhandled exceptions into problem details. Domain rule violations become 400/409 with
/// their code; everything else becomes a generic 500 without any internal detail.
/// </summary>
internal sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private const int ClientClosedRequest = 499;

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            // The client went away; nothing to report.
            httpContext.Response.StatusCode = ClientClosedRequest;
            return true;
        }

        var (status, code) = Classify(exception);

        if (status >= StatusCodes.Status500InternalServerError)
        {
            LogUnhandled(logger, exception, httpContext.Request.Method);
        }
        else
        {
            LogHandled(logger, code, status);
        }

        httpContext.Response.StatusCode = status;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = status >= StatusCodes.Status500InternalServerError
                    ? "An unexpected error occurred."
                    : "The request could not be completed.",
                Extensions = { [ProblemDetailsSetup.CodeKey] = code },
            },
        });
    }

    /// <summary>The row changed since the client read it (stale <c>rowVersion</c>).</summary>
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";

    private static (int Status, string Code) Classify(Exception exception) => exception switch
    {
        DomainException { Kind: DomainErrorKind.Validation } domain => (StatusCodes.Status400BadRequest, domain.Code),
        DomainException domain => (StatusCodes.Status409Conflict, domain.Code),
        Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, ConcurrencyConflict),
        BadHttpRequestException bad => (bad.StatusCode, ErrorCodes.ForStatus(bad.StatusCode)),
        _ => (StatusCodes.Status500InternalServerError, ErrorCodes.Internal),
    };

    [LoggerMessage(EventId = 1000, Level = LogLevel.Error, Message = "Unhandled exception while processing {Method} request")]
    private static partial void LogUnhandled(ILogger logger, Exception exception, string method);

    [LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "Request rejected with {Code} ({Status})")]
    private static partial void LogHandled(ILogger logger, string code, int status);
}
