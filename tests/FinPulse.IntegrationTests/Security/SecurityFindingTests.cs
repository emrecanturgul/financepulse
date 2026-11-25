using System.Net;
using FinPulse.IntegrationTests.Infrastructure;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Security;

// One test per confirmed finding from the security review. Each fails on today's code and is skipped
// until the fix lands; removing the Skip is part of the fix.
public sealed class SecurityFindingTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact(Skip = "Security finding S-1, awaiting fix")]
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

    [Fact(Skip = "Security finding S-2, awaiting fix")]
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

    [Fact(Skip = "Security finding S-3, awaiting fix")]
    public async Task S3_401_does_not_tell_the_caller_why_its_token_failed()
    {
        var session = await RegisterAsync(_client);
        var forged = TokenForge.Create(TokenForge.RandomKey(), TokenForge.ClaimsFor(session, "Manager"));

        using var response = await GetMeAsync(_client, forged);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var challenge = string.Join(" ", response.Headers.WwwAuthenticate.Select(h => h.ToString()));
        Assert.DoesNotContain("error_description", challenge);
    }

    [Fact(Skip = "Security finding S-4, awaiting fix")]
    public async Task S4_https_responses_carry_hsts_outside_development()
    {
        // HSTS skips localhost by design, so the request uses a public-looking host name.
        var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://api.finpulse.example"),
            HandleCookies = false,
            AllowAutoRedirect = false,
        });

        using var response = await PostLoginAsync(client, NewEmail(), "yanlis-parola-123");

        Assert.True(response.Headers.Contains("Strict-Transport-Security"));
    }
}
