using EventManagement.Application.Common.Exceptions;
using EventManagement.Domain.Common;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.Api.Infrastructure;

/// <summary>
/// Translates exceptions into RFC 9457 problem details. Internal details (stack traces, SQL, messages
/// of unexpected exceptions) are never returned to the client; they are logged with the trace id.
/// </summary>
internal sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ProblemDetails problem = exception switch
        {
            ValidationException ve => new ValidationProblemDetails(
                ve.Errors
                    .GroupBy(e => ToCamelCase(e.PropertyName))
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "One or more validation errors occurred.",
            },
            InvalidQueryException => Problem(StatusCodes.Status400BadRequest, "Invalid query", exception.Message),
            NotFoundException => Problem(StatusCodes.Status404NotFound, "Not found", exception.Message),
            ConcurrencyConflictException => Problem(StatusCodes.Status409Conflict, "Concurrency conflict", exception.Message),
            DomainException => Problem(StatusCodes.Status422UnprocessableEntity, "Business rule violated", exception.Message),
            OperationCanceledException when cancellationToken.IsCancellationRequested
                => Problem(499, "Client closed request", null),
            _ => Problem(StatusCodes.Status500InternalServerError, "An unexpected error occurred.", null),
        };

        if (problem.Status >= 500)
        {
            LogUnhandled(logger, exception, httpContext.TraceIdentifier);
        }

        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    private static ProblemDetails Problem(int status, string title, string? detail)
        => new() { Status = status, Title = title, Detail = detail };

    private static string ToCamelCase(string name)
        => string.IsNullOrEmpty(name) ? name : char.ToLowerInvariant(name[0]) + name[1..];

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception. TraceId={TraceId}")]
    private static partial void LogUnhandled(ILogger logger, Exception exception, string traceId);
}
