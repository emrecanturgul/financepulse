using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;

namespace FinPulse.Api.ExceptionHandling;

// Validation failures are the client's mistake, so they become 400 with per-field errors instead of a generic 500.
internal sealed class ValidationExceptionHandler(IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not ValidationException validationException)
            return false;

        // Grouped by field because one field can break several rules at once; the form shows them together.
        var errors = validationException.Errors
            .GroupBy(failure => failure.PropertyName)
            .ToDictionary(group => group.Key, group => group.Select(failure => failure.ErrorMessage).Distinct().ToArray());

        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;

        await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new HttpValidationProblemDetails(errors)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Gönderilen veriler geçersiz.",
            },
        });

        // Handled even if the client refuses JSON: the 400 status alone is still the correct answer.
        return true;
    }
}
