namespace Videomatic.Tests.Cli;

public sealed class ListFixture(PostgresContainer postgres) : CommandLineTest(postgres)
{
    [Fact]
    public async Task An_empty_library_says_how_to_add_a_video()
    {
        await SignIn();

        var list = await Videomatic.Run(["videos", "list"]);

        Assert.Equal(Success, list.ExitCode);
        Assert.Equal("No videos yet. Add one: videomatic videos add <address>", list.Output.Trim());
    }

    [Fact]
    public async Task Every_video_is_listed_with_its_state_oldest_first()
    {
        await SignIn();
        await Videomatic.Run(["videos", "add", "https://youtu.be/BaOAjmj1Sdk"]);
        await Videomatic.Run(["videos", "add", "https://youtu.be/-aOAjmj1S_k"]);

        var list = await Videomatic.Run(["videos", "list"]);

        Assert.Equal(Success, list.ExitCode);
        Assert.Equal(
            ["ID    Provider ID  State", "1     BaOAjmj1Sdk  Submitted", "2     -aOAjmj1S_k  Submitted"],
            list.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd()));
    }

    [Fact]
    public async Task One_video_is_got_by_its_id()
    {
        await SignIn();
        await Videomatic.Run(["videos", "add", "https://youtu.be/BaOAjmj1Sdk"]);
        await Videomatic.Run(["videos", "add", "https://youtu.be/-aOAjmj1S_k"]);

        var got = await Videomatic.Run(["videos", "get", "2"]);

        Assert.Equal(Success, got.ExitCode);
        Assert.Equal(
            ["ID    Provider ID  State", "2     -aOAjmj1S_k  Submitted"],
            got.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd()));
    }

    [Fact]
    public async Task A_video_the_library_does_not_have_is_said_to_be_missing()
    {
        await SignIn();

        var got = await Videomatic.Run(["videos", "get", "12345"]);

        Assert.NotEqual(Success, got.ExitCode);
        Assert.Equal("There is no such Video.", got.Error.Trim());
    }
}
