using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Videomatic.Tests.Support;

namespace Videomatic.Tests.Api.Authentication;

public sealed class AccessTokenFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task A_request_with_the_token_from_the_config_folder_is_accepted()
    {
        using var client = App.CreateClient(AccessToken);

        var response = await client.GetAsync("/videos", Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("[]", await response.Content.ReadAsStringAsync(Cancellation));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Bearer")]
    [InlineData("Bearer not-the-token")]
    [InlineData("Basic {token}")]
    [InlineData("{token}")]
    public async Task A_request_without_the_token_is_refused(string? authorization)
    {
        using var client = App.CreateAnonymousClient();
        if (authorization is not null)
        {
            client.DefaultRequestHeaders.TryAddWithoutValidation(
                "Authorization", authorization.Replace("{token}", AccessToken));
        }

        var list = await client.GetAsync("/videos", Cancellation);
        var submit = await client.PostAsJsonAsync(
            "/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, submit.StatusCode);
        using var signedIn = App.CreateClient(AccessToken);
        Assert.Equal("[]", await signedIn.GetStringAsync("/videos", Cancellation));
    }

    [Fact]
    public async Task A_refused_request_is_logged_as_a_warning()
    {
        using var client = App.CreateAnonymousClient();

        await client.GetAsync("/videos", Cancellation);

        Assert.Contains(Logs.Entries, entry =>
            entry.Level == LogLevel.Warning && entry.Message.Contains("access token", StringComparison.Ordinal));
    }

    [Fact]
    public void Only_the_owner_can_read_the_token_file()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows has no Unix file modes.");
        }
        else
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(AccessTokenFile));
        }
    }

    [Fact]
    public async Task The_token_stays_the_same_when_the_app_restarts()
    {
        var first = AccessToken;

        await RestartApp();

        Assert.Equal(first, AccessToken);
        using var client = App.CreateClient(first);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/videos", Cancellation)).StatusCode);
    }

    [Fact]
    public async Task Deleting_the_token_file_and_restarting_replaces_the_token()
    {
        var old = AccessToken;
        File.Delete(AccessTokenFile);

        await RestartApp();

        Assert.NotEqual(old, AccessToken);
        using var refused = App.CreateClient(old);
        Assert.Equal(HttpStatusCode.Unauthorized, (await refused.GetAsync("/videos", Cancellation)).StatusCode);
        using var accepted = App.CreateClient(AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await accepted.GetAsync("/videos", Cancellation)).StatusCode);
    }

    [Fact]
    public async Task The_token_is_never_logged()
    {
        using var client = App.CreateClient(AccessToken);
        await client.PostAsJsonAsync("/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);
        await client.GetAsync("/videos", Cancellation);

        Assert.NotEmpty(Logs.Entries);
        Assert.DoesNotContain(Logs.Entries, entry => entry.Text.Contains(AccessToken, StringComparison.Ordinal));
    }
}
