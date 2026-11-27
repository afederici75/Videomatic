namespace Videomatic.Tests.Cli;

public sealed class ListFixture(PostgresContainer postgres) : CommandLineTest(postgres)
{
    [Fact]
    public async Task An_empty_library_says_how_to_add_a_video()
    {
        await SignIn();

        var list = await Videomatic.Run(["list"]);

        Assert.Equal(Success, list.ExitCode);
        Assert.Equal("No videos yet. Add one: videomatic add <address>", list.Output.Trim());
    }

    [Fact]
    public async Task Every_video_is_listed_with_its_state_oldest_first()
    {
        YouTube.Answers(FakeProvider.Details("How Tides Really Work"));
        YouTube.RefusesNext("Private video.");
        await SignIn();
        await Videomatic.Run(["add", "https://youtu.be/-aOAjmj1S_k"]);
        await Videomatic.Run(["add", "https://youtu.be/BaOAjmj1Sdk"]);

        var list = await Videomatic.Run(["list"]);

        Assert.Equal(Success, list.ExitCode);
        Assert.Equal(
            [
                "ID           State      Title",
                "-aOAjmj1S_k  Failed",
                "             Private video.",
                "BaOAjmj1Sdk  Importing  How Tides Really Work",
            ],
            list.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd()));
    }
}
