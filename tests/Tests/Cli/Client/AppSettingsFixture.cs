using Microsoft.AspNetCore.Builder;

namespace Videomatic.Tests.Cli.Client;

public sealed class AppSettingsFixture(PostgresContainer postgres) : CommandLineTest(postgres)
{
    [Fact]
    public async Task The_settings_in_the_environment_reach_the_app()
    {
        PointAtApp();

        var list = await Videomatic.RunAsync(["videos", "list"]);

        Assert.Equal(Success, list.ExitCode);
        Assert.DoesNotContain(AccessToken, list.Output + list.Error);
    }

    [Theory]
    [InlineData("not-the-token")]
    [InlineData("")]
    [InlineData("tökén")]
    public async Task A_wrong_token_is_refused(string token)
    {
        PointAtApp();
        Videomatic.Token = token;

        var list = await Videomatic.RunAsync(["videos", "list"]);

        Assert.Equal(Error, list.ExitCode);
        Assert.True(
            list.Error.Contains("The app refused the token", StringComparison.Ordinal)
            || list.Error.Contains("Set Videomatic:Address and Videomatic:Token", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("localhost:5080")]
    [InlineData("ftp://localhost")]
    [InlineData("nonsense")]
    public async Task An_app_address_that_is_not_http_is_refused(string address)
    {
        PointAtApp();
        Videomatic.Address = address;

        var list = await Videomatic.RunAsync(["videos", "list"]);

        Assert.Equal(Error, list.ExitCode);
        Assert.Contains("must start with http://", list.Error);
    }

    [Fact]
    public async Task An_app_that_cannot_be_reached_is_reported()
    {
        PointAtApp();
        // Port 1 is reserved, so nothing answers there.
        Videomatic.Address = "http://127.0.0.1:1";

        var list = await Videomatic.RunAsync(["videos", "list"]);

        Assert.Equal(Error, list.ExitCode);
        Assert.Contains("Cannot reach the app at http://127.0.0.1:1", list.Error);
    }

    [Fact]
    public async Task Something_else_answering_at_the_address_is_reported()
    {
        await using var other = await StandInApp.StartAsync(
            stand => stand.MapGet("/videos", () => "<html>Welcome</html>"), TestContext.Current.CancellationToken);
        PointAtApp();
        Videomatic.Address = other.Address.ToString();

        var list = await Videomatic.RunAsync(["videos", "list"]);

        Assert.Equal(Error, list.ExitCode);
        Assert.Contains("is not Videomatic", list.Error);
    }

    [Fact]
    public async Task Something_else_answering_with_other_json_is_reported()
    {
        await using var other = await StandInApp.StartAsync(
            stand => stand.MapGet("/videos", () => new { }), TestContext.Current.CancellationToken);
        PointAtApp();
        Videomatic.Address = other.Address.ToString();

        var list = await Videomatic.RunAsync(["videos", "list"]);

        Assert.Equal(Error, list.ExitCode);
        Assert.Contains("is not Videomatic", list.Error);
    }
}
