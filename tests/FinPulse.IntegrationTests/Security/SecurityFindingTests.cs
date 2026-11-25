using System.Net;
using FinPulse.IntegrationTests.Infrastructure;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Security;

// One test per confirmed finding from the security review (S-1 to S-4). Each failed before its fix
// and now guards against a regression.
public sealed class SecurityFindingTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact]
    public async Task S1_repeated_failed_logins_are_throttled()
    {
        var victim = await RegisterAsync(_client);

        var statuses = new List<HttpStatusCode>();
        for (var attempt = 0; attempt < 20; attempt++)
        {
            using var response = await PostLoginAsync(_client, victim.Email, $"tahmin-{attempt:D4}-parola");
            statuses.Add(response.StatusCode);
        }

        Assert.Contains(HttpStatusCode.TooManyRequests, statuses);
    }

    [Fact]
    public async Task S2_simultaneous_registrations_with_one_email_never_return_500()
    {
        var email = NewEmail("race");

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => PostRegisterAsync(_client, email)));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.Created),
            r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        foreach (var response in responses)
            response.Dispose();
    }

    [Fact]
    public async Task S3_401_does_not_tell_the_caller_why_its_token_failed()
    {
        var session = await RegisterAsync(_client);
        var forged = TokenForge.Create(TokenForge.RandomKey(), TokenForge.ClaimsFor(session, "Manager"));

        using var response = await GetMeAsync(_client, forged);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var challenge = string.Join(" ", response.Headers.WwwAuthenticate.Select(h => h.ToString()));
        Assert.DoesNotContain("error_description", challenge);
    }

    [Fact]
    public async Task S4_https_responses_carry_hsts_outside_development()
    {
        // HSTS skips localhost by design, so the request uses a public-looking host name.
        var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://api.finpulse.example"),
            HandleCookies = false,
            AllowAutoRedirect = false,
        });

        // A successful response: the exception handler clears all headers (HSTS included) before writing an error,
        // which is standard ASP.NET Core behaviour; browsers learn the policy from the first successful HTTPS response.
        using var response = await PostRegisterAsync(client, NewEmail("hsts"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(response.Headers.Contains("Strict-Transport-Security"));
    }
}
