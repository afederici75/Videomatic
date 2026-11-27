namespace Videomatic.Tests.Cli;

public sealed class AddFixture(PostgresContainer postgres) : CommandLineTest(postgres)
{
    [Fact]
    public async Task A_new_video_is_watched_until_its_note_is_written()
    {
        YouTube.Answers(FakeProvider.Details("How Tides Really Work"));
        await SignIn();

        var add = await Videomatic.Run(["add", "https://youtu.be/BaOAjmj1Sdk"]);

        Assert.Equal(Success, add.ExitCode);
        Assert.Collection(
            Lines(add.Output),
            title => Assert.Equal("How Tides Really Work", title),
            details => Assert.Matches(@"^  ✓ Details   \d+s$", details),
            end => Assert.Equal("Note written. This version stops here.", end));
        Assert.True(Vault.Has("Videomatic/Videos/How Tides Really Work.md"));
        var list = await Videomatic.Run(["list"]);
        Assert.Matches(@"BaOAjmj1Sdk\s+Importing\s+How Tides Really Work", list.Output);
    }

    [Fact]
    public async Task A_video_that_fails_shows_why_and_how_to_try_again()
    {
        YouTube.RefusesNext("Private video. Sign in if you've been granted access to this video");
        await SignIn();

        var add = await Videomatic.Run(["add", "BaOAjmj1Sdk"]);

        Assert.Equal(Failed, add.ExitCode);
        Assert.Equal(
            [
                "BaOAjmj1Sdk",
                "  ✗ Details   Private video. Sign in if you've been granted access to this video",
                "Failed. Add it again to start over: videomatic add BaOAjmj1Sdk",
            ],
            Lines(add.Output));
    }

    [Fact]
    public async Task A_failed_video_can_be_added_again()
    {
        YouTube.RefusesNext("Private video.");
        await SignIn();
        await Videomatic.Run(["add", "BaOAjmj1Sdk"]);

        var again = await Videomatic.Run(["add", "BaOAjmj1Sdk"]);

        Assert.Equal(Success, again.ExitCode);
        Assert.Contains("Note written.", again.Output);
    }

    [Fact]
    public async Task Ctrl_c_stops_watching_and_leaves_the_import_running()
    {
        var held = YouTube.HoldsNext();
        await SignIn();
        using var add = Videomatic.Start(["add", "BaOAjmj1Sdk"]);
        await Wait.Until(() => YouTube.Asked.Count > 0, "the details Job to start");
        // Long enough for the command line to be watching.
        await Wait.AWhile();

        add.Interrupt();
        var run = await add.Finish();

        Assert.Equal(Error, run.ExitCode);
        Assert.Contains("Stopped watching. The Import carries on.", run.Output);
        held.SetResult(FakeProvider.Details("How Tides Really Work"));
        await Vault.WaitForNote("Videomatic/Videos/How Tides Really Work.md");
        Assert.Single(YouTube.Asked);
    }

    [Fact]
    public async Task While_the_app_is_out_of_reach_the_command_line_says_so_and_keeps_trying()
    {
        YouTube.HangsNext();
        await SignIn();
        var port = App.Address.Port;
        using var add = Videomatic.Start(["add", "BaOAjmj1Sdk"]);
        await Wait.Until(() => YouTube.Asked.Count > 0, "the details Job to start");
        await Wait.AWhile();

        await StopApp();
        await Wait.Until(() => add.Output.Contains("Cannot reach the app", StringComparison.Ordinal), "the notice");
        StartApp(port);
        var run = await add.Finish();

        Assert.Equal(Success, run.ExitCode);
        Assert.Single(Lines(run.Output), line => line.Contains("Still trying.", StringComparison.Ordinal));
        Assert.Contains("Note written.", run.Output);
    }

    [Fact]
    public async Task A_video_waiting_for_the_vault_says_why()
    {
        await SignIn();
        Vault.Disconnect();
        using var add = Videomatic.Start(["add", "BaOAjmj1Sdk"]);
        // Twice the time between two looks.
        await Task.Delay(TimeSpan.FromSeconds(3), Cancellation);

        add.Interrupt();
        var run = await add.Finish();

        Assert.Contains($"The Vault at {Vault.Path} cannot be reached", run.Output);
        Assert.Matches(@"· Details   The Vault at ", run.Output);
        var list = await Videomatic.Run(["list"]);
        Assert.Contains($"The Vault at {Vault.Path} cannot be reached", list.Output);
    }

    [Fact]
    public async Task Adding_a_known_video_says_it_is_already_there()
    {
        await SignIn();
        await Videomatic.Run(["add", "https://youtu.be/BaOAjmj1Sdk"]);

        var again = await Videomatic.Run(["add", "https://www.youtube.com/watch?v=BaOAjmj1Sdk"]);

        Assert.Equal(Error, again.ExitCode);
        Assert.Equal("Already in the library.", again.Error.Trim());
    }

    [Fact]
    public async Task A_video_can_be_added_by_its_youtube_id()
    {
        await SignIn();

        var add = await Videomatic.Run(["add", "-aOAjmj1S_k"]);

        Assert.Equal(Success, add.ExitCode);
        Assert.Contains("Video -aOAjmj1S_k", add.Output);
    }

    [Fact]
    public async Task An_address_the_app_refuses_is_explained()
    {
        await SignIn();

        var add = await Videomatic.Run(["add", "https://vimeo.com/76979871"]);

        Assert.Equal(Error, add.ExitCode);
        Assert.Contains("Only YouTube addresses and IDs are accepted.", add.Error);
    }

    [Fact]
    public async Task Adding_before_signing_in_says_how_to_sign_in()
    {
        var add = await Videomatic.Run(["add", "https://youtu.be/BaOAjmj1Sdk"]);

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

        var add = await Videomatic.Run(["add", "https://youtu.be/BaOAjmj1Sdk"]);

        Assert.Equal(Error, add.ExitCode);
        Assert.Contains("The app refused the saved token. Run: videomatic login <app address>", add.Error);
    }

    [Fact]
    public async Task Nothing_a_title_holds_can_steer_the_terminal()
    {
        await Vault.Write(
            "Mine.md", "---\nvideomatic_id: BaOAjmj1Sdk\ntitle: \"Red\\e[31m and\\nmore\"\n---\n");
        await SignIn();

        var add = await Videomatic.Run(["add", "BaOAjmj1Sdk"]);
        var list = await Videomatic.Run(["list"]);

        Assert.DoesNotContain('\u001b', add.Output + list.Output);
        Assert.Contains("Red[31m and more", add.Output);
        Assert.Contains("Red[31m and more", list.Output);
    }

    private static IEnumerable<string> Lines(string output) =>
        output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd());

    [Theory]
    [InlineData("add")]
    [InlineData("frobnicate")]
    [InlineData]
    public async Task A_command_line_that_makes_no_sense_ends_with_the_error_code(params string[] arguments)
    {
        var run = await Videomatic.Run(arguments);

        Assert.Equal(Error, run.ExitCode);
        Assert.NotEmpty(run.Error);
    }
}
