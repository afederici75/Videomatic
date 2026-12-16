using System.Text.Json;

namespace Videomatic.Tests.Cli.Videos;

public sealed class SubmitFixture(PostgresContainer postgres) : CommandLineTest(postgres)
{
    [Fact]
    public async Task A_new_video_is_submitted_and_listed_as_submitted()
    {
        PointAtApp();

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
        PointAtApp();
        await Videomatic.RunAsync(["videos", "submit", "https://youtu.be/BaOAjmj1Sdk"]);

        var again = await Videomatic.RunAsync(["videos", "submit", "https://www.youtube.com/watch?v=BaOAjmj1Sdk"]);

        Assert.Equal(Error, again.ExitCode);
        Assert.Equal("Already in the library.", again.Error.Trim());
    }

    [Fact]
    public async Task A_video_that_is_live_is_not_added_and_says_why()
    {
        PointAtApp();
        YouTube.RefusesNext("Cannot add a live video.");

        var add = await Videomatic.RunAsync(["videos", "submit", "https://youtu.be/BaOAjmj1Sdk"]);

        Assert.Equal(Error, add.ExitCode);
        Assert.Equal("Cannot add a live video.", add.Error.Trim());
        Assert.Empty(Answer((await Videomatic.RunAsync(["videos", "list"])).Output).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task A_video_is_not_added_when_youtube_gives_no_details_and_the_person_is_told_why()
    {
        PointAtApp();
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
        PointAtApp();

        var add = await Videomatic.RunAsync(["videos", "submit", "-aOAjmj1S_k"]);

        Assert.Equal(Success, add.ExitCode);
        Assert.Equal("-aOAjmj1S_k", Answer(add.Output).GetProperty("providerVideoId").GetString());
    }

    [Fact]
    public async Task An_address_the_app_refuses_is_explained()
    {
        PointAtApp();

        var add = await Videomatic.RunAsync(["videos", "submit", "https://vimeo.com/76979871"]);

        Assert.Equal(Error, add.ExitCode);
        Assert.Contains("Only YouTube addresses and IDs are accepted.", add.Error);
    }

    [Fact]
    public async Task Submitting_before_the_settings_are_set_says_what_to_set()
    {
        var submit = await Videomatic.RunAsync(["videos", "submit", "https://youtu.be/BaOAjmj1Sdk"]);

        Assert.Equal(Error, submit.ExitCode);
        Assert.Contains("Set Videomatic:Address and Videomatic:Token", submit.Error);
    }

    [Fact]
    public async Task A_replaced_token_is_refused_and_the_setting_to_check_is_named()
    {
        PointAtApp();
        await RestartAppAsync(newAccessToken: true);
        // The restarted app listens elsewhere, and asks for another token.
        Videomatic.Address = App.Address.ToString();

        var submit = await Videomatic.RunAsync(["videos", "submit", "https://youtu.be/BaOAjmj1Sdk"]);

        Assert.Equal(Error, submit.ExitCode);
        Assert.Contains("The app refused the token. Check Videomatic:Token.", submit.Error);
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
