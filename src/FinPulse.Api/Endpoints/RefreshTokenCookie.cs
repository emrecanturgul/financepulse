namespace FinPulse.Api.Endpoints;

// The refresh token travels only in this cookie, never in a response body (OWASP: keep it out of JavaScript's reach).
internal static class RefreshTokenCookie
{
    public const string Name = "finpulse_refresh";

    public static string? Read(HttpRequest request) => request.Cookies[Name];

    public static void Write(HttpResponse response, string token, DateTimeOffset expiresAt) =>
        response.Cookies.Append(Name, token, CreateOptions(expiresAt));

    // Deleting needs the same Path as writing, otherwise the browser keeps the original cookie.
    public static void Delete(HttpResponse response) =>
        response.Cookies.Delete(Name, CreateOptions(expiresAt: null));

    private static CookieOptions CreateOptions(DateTimeOffset? expiresAt) => new()
    {
        // Not readable from JavaScript, so an XSS bug cannot steal the long-lived token.
        HttpOnly = true,
        // HTTPS only; browsers treat http://localhost as secure, so development still works.
        Secure = true,
        // Never sent on requests started by other sites, which blocks CSRF against refresh and logout.
        SameSite = SameSiteMode.Strict,
        // Sent only to the auth endpoints, not with every API call.
        Path = "/api/auth",
        Expires = expiresAt,
        // Required for sign-in, so it is not subject to cookie consent.
        IsEssential = true,
    };
}
