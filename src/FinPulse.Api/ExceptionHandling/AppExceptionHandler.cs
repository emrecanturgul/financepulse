using FinPulse.Application.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FinPulse.Api.ExceptionHandling;

// Maps expected business failures to their HTTP status; their messages are written for users, so they are returned.
internal sealed class AppExceptionHandler(IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not AppException appException)
            return false;

        var (status, title) = appException switch
        {
            ConflictException => (StatusCodes.Status409Conflict, "İşlem mevcut verilerle çakışıyor."),
            UnauthorizedException => (StatusCodes.Status401Unauthorized, "Kimlik doğrulanamadı."),
            ExternalServiceException => (StatusCodes.Status502BadGateway, "Dış servis yanıt vermedi."),
            NotFoundException => (StatusCodes.Status404NotFound, "Kayıt bulunamadı."),
            TooManyRequestsException => (StatusCodes.Status429TooManyRequests, "Çok fazla istek."),
            // A new AppException type without a mapping is a programming mistake; let the catch-all report it.
            _ => (0, ""),
        };

        if (status == 0)
            return false;

        httpContext.Response.StatusCode = status;

        // Tells well-behaved clients exactly when to try again (RFC 9110).
        if (appException is TooManyRequestsException tooMany)
            httpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(tooMany.RetryAfter.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);

        await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = title,
                Detail = appException.Message,
            },
        });

        return true;
    }
}
