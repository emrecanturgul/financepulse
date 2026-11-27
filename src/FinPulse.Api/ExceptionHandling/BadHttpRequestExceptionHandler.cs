using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FinPulse.Api.ExceptionHandling;

// The framework throws this for requests it cannot read (malformed JSON, body too large) and already sets the right
// status code on it. Without this handler the catch-all would turn a client mistake into a 500.
internal sealed class BadHttpRequestExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<BadHttpRequestExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not BadHttpRequestException badRequest)
            return false;

        // Warning, not error: the server is fine. The framework message names the parameter, never the body content.
        logger.LogWarning("Unreadable request for {Method} {Path} ({StatusCode}): {Reason}",
            httpContext.Request.Method, httpContext.Request.Path, badRequest.StatusCode, badRequest.Message);

        httpContext.Response.StatusCode = badRequest.StatusCode;

        await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = badRequest.StatusCode,
                Title = "İstek okunamadı.",
                // Framework text would expose internal type names, so the client gets a fixed explanation instead.
                Detail = badRequest.StatusCode == StatusCodes.Status413PayloadTooLarge
                    ? "İstek gövdesi izin verilen boyutu aşıyor."
                    // Also raised for bad query values (?type=foo), so the text names both places.
                    : "İstek okunamadı. Gönderilen JSON gövdesini ya da adres parametrelerinin (ör. tarih, tür) biçimini kontrol edin.",
            },
        });

        return true;
    }
}
