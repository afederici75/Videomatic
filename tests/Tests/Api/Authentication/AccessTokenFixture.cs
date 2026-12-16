namespace Videomatic.Tests.Api.Authentication;

public sealed class AccessTokenFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task A_request_with_the_apps_token_is_accepted()
    {
        using var client = App.CreateClient(AccessToken);

        var response = await client.GetAsync("/videos", Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("""{"items":[]}""", await response.Content.ReadAsStringAsync(Cancellation));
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
        Assert.Equal("""{"items":[]}""", await signedIn.GetStringAsync("/videos", Cancellation));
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
    public async Task Starting_with_another_token_refuses_the_old_one()
    {
        var old = AccessToken;

        await RestartAppAsync(newAccessToken: true);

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
