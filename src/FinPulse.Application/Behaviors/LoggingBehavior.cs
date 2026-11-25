using System.Diagnostics;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace FinPulse.Application.Behaviors;

// Outermost behavior: every request gets exactly one outcome line with its duration, including rejected ones.
internal sealed class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> Handle(TRequest request, Func<Task<TResponse>> next, CancellationToken cancellationToken)
    {
        // Only the type name is logged, never the request itself: commands will carry passwords and tokens (task 31).
        var requestName = typeof(TRequest).Name;
        var startedAt = Stopwatch.GetTimestamp();

        try
        {
            var response = await next();
            logger.LogInformation("{RequestName} succeeded in {ElapsedMs:0.0} ms",
                requestName, Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            return response;
        }
        catch (ValidationException exception)
        {
            // Field names only; attempted values may be personal data.
            var fields = exception.Errors.Select(failure => failure.PropertyName).Distinct().ToArray();
            logger.LogWarning("{RequestName} rejected by validation in {ElapsedMs:0.0} ms, fields: {InvalidFields}",
                requestName, Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds, fields);
            throw;
        }
        catch (AppException exception)
        {
            // Expected outcomes (wrong password, duplicate email): worth a warning, not an error alarm.
            logger.LogWarning("{RequestName} rejected in {ElapsedMs:0.0} ms with {ExceptionType}",
                requestName, Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds, exception.GetType().Name);
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The client went away; that is not a server error.
            logger.LogInformation("{RequestName} cancelled after {ElapsedMs:0.0} ms",
                requestName, Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            throw;
        }
        catch (Exception exception)
        {
            // No exception object here: GlobalExceptionHandler logs the stack trace once, this line adds the request name.
            logger.LogError("{RequestName} failed after {ElapsedMs:0.0} ms with {ExceptionType}",
                requestName, Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds, exception.GetType().Name);
            throw;
        }
    }
}
