using System.Text.Json;

namespace Videomatic.Tests.Cli.Videos;

public sealed class SubmitFixture(PostgresContainer postgres) : CommandLineTest(postgres)
{
    [Fact]
    public async Task A_new_video_is_submitted_and_listed_as_submitted()
    {
        await SignInAsync();

        var add = await Videomatic.RunAsync(["videos", "submit", "https://youtu.be/BaOAjmj1Sdk"]);

        Assert.Equal(Success, add.ExitCode);
        Assert.Equal(1, Answer(add.Output).GetProperty("id").GetInt32());
        Assert.Equal("BaOAjmj1Sdk", Answer(add.Output).GetProperty("providerVideoId").GetString());
        var list = await Videomatic.RunAsync(["videos", "list"]);
        var item = Answer(list.Output).GetProperty("items")[0];
        Assert.Equal("BaOAjmj1Sdk", item.GetProperty("providerVideoId").GetString());
        Assert.Equal("Submitted", item.GetProperty("state").GetString());
    }

    [Fact]
    public async Task Adding_a_known_video_says_it_is_already_there()
    {
        await SignInAsync();
        await Videomatic.RunAsync(["videos", "submit", "https://youtu.be/BaOAjmj1Sdk"]);

        var again = await Videomatic.RunAsync(["videos", "submit", "https://www.youtube.com/watch?v=BaOAjmj1Sdk"]);

        Assert.Equal(Error, again.ExitCode);
        Assert.Equal("Already in the library.", again.Error.Trim());
    }

    [Fact]
    public async Task A_video_that_is_live_is_not_added_and_says_why()
    {
        await SignInAsync();
        YouTube.RefusesNext("Cannot add a live video.");

        var add = await Videomatic.RunAsync(["videos", "submit", "https://youtu.be/BaOAjmj1Sdk"]);

        Assert.Equal(Error, add.ExitCode);
        Assert.Equal("Cannot add a live video.", add.Error.Trim());
        Assert.Empty(Answer((await Videomatic.RunAsync(["videos", "list"])).Output).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task A_video_is_not_added_when_youtube_gives_no_details_and_the_person_is_told_why()
    {
        await SignInAsync();
        YouTube.FailsNext("Unable to download webpage");

        var add = await Videomatic.RunAsync(["videos", "submit", "https://youtu.be/BaOAjmj1Sdk"]);

        Assert.Equal(Error, add.ExitCode);
        Assert.Equal(
            "Could not add this video: Unable to download webpage",
            add.Error.Trim());
        Assert.Empty(Answer((await Videomatic.RunAsync(["videos", "list"])).Output).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task A_video_can_be_added_by_its_youtube_id()
    {
        await SignInAsync();

        var add = await Videomatic.RunAsync(["videos", "submit", "-aOAjmj1S_k"]);

        Assert.Equal(Success, add.ExitCode);
        Assert.Equal("-aOAjmj1S_k", Answer(add.Output).GetProperty("providerVideoId").GetString());
    }

    [Fact]
    public async Task An_address_the_app_refuses_is_explained()
    {
        await SignInAsync();

        var add = await Videomatic.RunAsync(["videos", "submit", "https://vimeo.com/76979871"]);

        Assert.Equal(Error, add.ExitCode);
        Assert.Contains("Only YouTube addresses and IDs are accepted.", add.Error);
    }

    [Fact]
    public async Task Adding_before_signing_in_says_how_to_sign_in()
    {
        var add = await Videomatic.RunAsync(["videos", "submit", "https://youtu.be/BaOAjmj1Sdk"]);

        Assert.Equal(Error, add.ExitCode);
        Assert.Contains("Not signed in. Run: videomatic login <app address>", add.Error);
    }

    [Fact]
    public async Task A_replaced_token_asks_the_person_to_sign_in_again()
    {
        await SignInAsync();
        File.Delete(AccessTokenFile);
        var address = App.Address;
        await RestartAppAsync();
        // The restarted app listens elsewhere, so point the saved sign-in at it.
        var saved = await File.ReadAllTextAsync(Videomatic.SignInFile, Cancellation);
        await File.WriteAllTextAsync(
            Videomatic.SignInFile,
            saved.Replace(address.Authority, App.Address.Authority, StringComparison.Ordinal),
            Cancellation);

        var add = await Videomatic.RunAsync(["videos", "submit", "https://youtu.be/BaOAjmj1Sdk"]);

        Assert.Equal(Error, add.ExitCode);
        Assert.Contains("The app refused the saved token. Run: videomatic login <app address>", add.Error);
    }

    [Theory]
    [InlineData("videos", "submit")]
    [InlineData("frobnicate")]
    [InlineData]
    public async Task A_command_line_that_makes_no_sense_ends_with_the_error_code(params string[] arguments)
    {
        var run = await Videomatic.RunAsync(arguments);

        Assert.Equal(Error, run.ExitCode);
        Assert.NotEmpty(run.Error);
    }

    private static JsonElement Answer(string output) => JsonDocument.Parse(output).RootElement;
}
