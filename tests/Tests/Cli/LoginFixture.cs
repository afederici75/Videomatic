using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
namespace Videomatic.Tests.Cli;

public sealed class LoginFixture(PostgresContainer postgres) : CommandLineTest(postgres)
{
    [Fact]
    public async Task Signing_in_with_the_apps_token_is_remembered()
    {
        var login = await Videomatic.Run(["login", App.Address.ToString()], AccessToken);

        Assert.Equal(Success, login.ExitCode);
        Assert.Contains("Signed in", login.Output);
        Assert.DoesNotContain(AccessToken, login.Output + login.Error);
        Assert.Equal(Success, (await Videomatic.Run(["list"])).ExitCode);
    }

    [Fact]
    public async Task Only_the_owner_can_read_what_signing_in_saves()
    {
        await SignIn();

        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows has no Unix file modes.");
        }
        else
        {
            Assert.Equal(
                UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Videomatic.SignInFile));
        }
    }

    [Theory]
    [InlineData("not-the-token")]
    [InlineData("")]
    [InlineData("tökén")]
    public async Task A_wrong_token_is_refused_and_nothing_is_saved(string token)
    {
        var login = await Videomatic.Run(["login", App.Address.ToString()], token);

        Assert.Equal(Error, login.ExitCode);
        Assert.Contains("The app refused that token.", login.Error);
        Assert.False(File.Exists(Videomatic.SignInFile));
    }

    [Theory]
    [InlineData("localhost:5080")]
    [InlineData("ftp://localhost")]
    [InlineData("nonsense")]
    public async Task An_app_address_that_is_not_http_is_refused(string address)
    {
        var login = await Videomatic.Run(["login", address], AccessToken);

        Assert.Equal(Error, login.ExitCode);
        Assert.Contains("must start with http://", login.Error);
    }

    [Fact]
    public async Task An_app_that_cannot_be_reached_is_reported()
    {
        // Port 1 is reserved, so nothing answers there.
        var login = await Videomatic.Run(["login", "http://127.0.0.1:1"], AccessToken);

        Assert.Equal(Error, login.ExitCode);
        Assert.Contains("Cannot reach the app at http://127.0.0.1:1", login.Error);
    }

    [Fact]
    public async Task Something_else_answering_at_the_address_is_reported()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var other = builder.Build();
        other.MapGet("/videos", () => "<html>Welcome</html>");
        await other.StartAsync(Cancellation);

        var login = await Videomatic.Run(["login", other.Urls.First()], AccessToken);

        Assert.Equal(Error, login.ExitCode);
        Assert.Contains("is not Videomatic", login.Error);
    }
}
