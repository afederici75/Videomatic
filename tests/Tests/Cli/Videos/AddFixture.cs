namespace Videomatic.Tests.Cli.Videos;

public sealed class AddFixture(PostgresContainer postgres) : CommandLineTest(postgres)
{
    // The command waits for the note, so the Worker has to write it.
    protected override bool FetchesDetails => true;

    [Fact]
    public async Task A_new_video_is_watched_until_its_note_is_written()
    {
        YouTube.Answers(FakeProvider.Details("How Tides Really Work"));
        await SignIn();

        var add = await Videomatic.Run(["videos", "add", "https://youtu.be/BaOAjmj1Sdk"]);

        Assert.Equal(Success, add.ExitCode);
        Assert.Contains("How Tides Really Work", add.Output);
        Assert.Matches(@"✓ Details   \d+s", add.Output);
        Assert.EndsWith("Note written. This version stops here.", add.Output.Trim());
        var list = await Videomatic.Run(["videos", "list"]);
        Assert.Matches(@"BaOAjmj1Sdk\s+DetailsFetched", list.Output);
    }

    [Fact]
    public async Task An_import_that_fails_says_why_and_ends_with_its_own_code()
    {
        await SignIn();
        // YouTube knows the video when it is submitted, and refuses it to the details Job.
        YouTube.KnowsNext();
        YouTube.RefusesNext("Private video.");

        var add = await Videomatic.Run(["videos", "add", "https://youtu.be/BaOAjmj1Sdk"]);

        Assert.Equal(ImportFailed, add.ExitCode);
        Assert.Contains("✗ Details   Private video.", add.Output);
        Assert.DoesNotContain("Note written", add.Output);
    }

    [Fact]
    public async Task Adding_a_known_video_says_it_is_already_there()
    {
        await SignIn();
        await Videomatic.Run(["videos", "add", "https://youtu.be/BaOAjmj1Sdk"]);

        var again = await Videomatic.Run(["videos", "add", "https://www.youtube.com/watch?v=BaOAjmj1Sdk"]);

        Assert.Equal(Error, again.ExitCode);
        Assert.Equal("Already in the library.", again.Error.Trim());
    }

    [Fact]
    public async Task A_video_that_is_live_is_not_added_and_says_why()
    {
        await SignIn();
        YouTube.RefusesNext("Cannot add a live video.");

        var add = await Videomatic.Run(["videos", "add", "https://youtu.be/BaOAjmj1Sdk"]);

        Assert.Equal(Error, add.ExitCode);
        Assert.Equal("Cannot add a live video.", add.Error.Trim());
        Assert.Contains("No videos", (await Videomatic.Run(["videos", "list"])).Output);
    }

    [Fact]
    public async Task A_video_is_not_added_when_youtube_gives_no_details_and_the_person_is_told_why()
    {
        await SignIn();
        YouTube.FailsNext("Unable to download webpage");

        var add = await Videomatic.Run(["videos", "add", "https://youtu.be/BaOAjmj1Sdk"]);

        Assert.Equal(Error, add.ExitCode);
        Assert.Equal(
            "Could not add this video: Unable to download webpage",
            add.Error.Trim());
        Assert.Contains("No videos", (await Videomatic.Run(["videos", "list"])).Output);
    }

    [Fact]
    public async Task A_video_can_be_added_by_its_youtube_id()
    {
        await SignIn();

        var add = await Videomatic.Run(["videos", "add", "-aOAjmj1S_k"]);

        Assert.Equal(Success, add.ExitCode);
        Assert.Contains("Note written", add.Output);
    }

    [Fact]
    public async Task An_address_the_app_refuses_is_explained()
    {
        await SignIn();

        var add = await Videomatic.Run(["videos", "add", "https://vimeo.com/76979871"]);

        Assert.Equal(Error, add.ExitCode);
        Assert.Contains("Only YouTube addresses and IDs are accepted.", add.Error);
    }

    [Fact]
    public async Task Adding_before_signing_in_says_how_to_sign_in()
    {
        var add = await Videomatic.Run(["videos", "add", "https://youtu.be/BaOAjmj1Sdk"]);

        Assert.Equal(Error, add.ExitCode);
        Assert.Contains("Not signed in. Run: videomatic login <app address>", add.Error);
    }

    [Fact]
    public async Task A_replaced_token_asks_the_person_to_sign_in_again()
    {
        await SignIn();
        File.Delete(AccessTokenFile);
        var address = App.Address;
        await RestartApp();
        // The restarted app listens elsewhere, so point the saved sign-in at it.
        var saved = await File.ReadAllTextAsync(Videomatic.SignInFile, Cancellation);
        await File.WriteAllTextAsync(
            Videomatic.SignInFile,
            saved.Replace(address.Authority, App.Address.Authority, StringComparison.Ordinal),
            Cancellation);

        var add = await Videomatic.Run(["videos", "add", "https://youtu.be/BaOAjmj1Sdk"]);

        Assert.Equal(Error, add.ExitCode);
        Assert.Contains("The app refused the saved token. Run: videomatic login <app address>", add.Error);
    }

    [Theory]
    [InlineData("videos", "add")]
    [InlineData("frobnicate")]
    [InlineData]
    public async Task A_command_line_that_makes_no_sense_ends_with_the_error_code(params string[] arguments)
    {
        var run = await Videomatic.Run(arguments);

        Assert.Equal(Error, run.ExitCode);
        Assert.NotEmpty(run.Error);
    }
}
