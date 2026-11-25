using System.Net;
using System.Text;
using FinPulse.IntegrationTests.Infrastructure;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Security;

// KVKK and session safety: credentials, tokens and personal data must never reach the log files.
public sealed class LogLeakTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact]
    public async Task Passwords_tokens_and_emails_never_appear_in_logs()
    {
        var email = NewEmail("logcheck");
        using var register = await PostRegisterAsync(_client, email);
        var accessToken = await ReadAccessTokenAsync(register);
        var refreshToken = ReadRefreshToken(register);

        using (await PostLoginAsync(_client, email, "yanlis-parola-LOGCHECK")) { }
        using (await _client.SendAsync(RawJson("/api/auth/login", "{\"email\":\"" + email + "\",\"password\":\"bozuk-LOGCHECK"))) { }
        using var refresh = await PostRefreshAsync(_client, refreshToken);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        using (await PostRefreshAsync(_client, refreshToken)) { }   // reuse detection logs a warning
        using (await GetMeAsync(_client, accessToken)) { }

        var logs = ReadAllLogs();

        Assert.Contains("RefreshSessionCommand", logs);             // proves the file really holds this run's lines
        Assert.DoesNotContain(Password, logs);
        Assert.DoesNotContain("yanlis-parola-LOGCHECK", logs);
        Assert.DoesNotContain("bozuk-LOGCHECK", logs);
        Assert.DoesNotContain(refreshToken, logs);
        Assert.DoesNotContain(accessToken, logs);
        Assert.DoesNotContain(email, logs);
    }

    private string ReadAllLogs()
    {
        var text = new StringBuilder();
        foreach (var file in Directory.GetFiles(factory.LogDirectory))
        {
            // The sink keeps the file open; share it instead of waiting for the host to stop.
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            text.Append(reader.ReadToEnd());
        }
        return text.ToString();
    }
}
