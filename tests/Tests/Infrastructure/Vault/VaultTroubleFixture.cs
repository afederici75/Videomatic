namespace Videomatic.Tests.Infrastructure.Vault;

/// <summary>Trouble with the Vault that only part of the work runs into.</summary>
public sealed class VaultTroubleFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private const string Id = "BaOAjmj1Sdk";
    private const UnixFileMode Everything =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    [Fact]
    public async Task A_vault_holding_a_note_that_cannot_be_read_is_not_a_reason_to_ask_youtube()
    {
        SkipUnlessPermissionsHold();
        await Vault.Write("Locked.md", "Someone else's.");
        SetMode(Vault.At("Locked.md"), UnixFileMode.None);

        var video = await Library.Submit(Id);
        var waiting = await Library.WaitFor(
            video, now => now.Reason?.Contains("Locked.md", StringComparison.Ordinal) == true, "a reason naming it");
        await Wait.AWhile();

        Assert.Equal(0, waiting.Jobs[0].Attempt);
        Assert.Empty(YouTube.Asked);
        SetMode(Vault.At("Locked.md"), Everything);
        Time.Skip(TimeSpan.FromMinutes(2));
        await Library.WaitForNote(video);
    }

    [Fact]
    public async Task A_removed_folder_waits_for_a_note_that_cannot_be_read_and_says_so()
    {
        SkipUnlessPermissionsHold();
        await Vault.Write("Locked.md", "Someone else's.");
        SetMode(Vault.At("Locked.md"), UnixFileMode.None);
        Directory.Delete(Vault.At("Videomatic"), recursive: true);

        var video = await Library.Submit(Id);
        await Library.WaitFor(
            video, now => now.Reason?.Contains("Locked.md", StringComparison.Ordinal) == true, "a reason naming it");
        Assert.False(Directory.Exists(Vault.At("Videomatic")));

        SetMode(Vault.At("Locked.md"), Everything);
        await Vault.WaitForNote($"Videomatic/Videos/Video {Id}.md");
    }

    [Theory]
    [InlineData("Videomatic")]
    [InlineData("Videomatic/Videos")]
    public async Task A_file_where_a_folder_belongs_puts_the_vault_out_of_reach(string folder)
    {
        Directory.Delete(Vault.At(folder), recursive: true);
        await File.WriteAllTextAsync(Vault.At(folder), "Mine.", Cancellation);

        var video = await Library.Submit(Id);

        await Library.WaitFor(
            video,
            now => now.Reason?.Contains($"{folder} is a file, not a folder", StringComparison.Ordinal) == true,
            "a reason naming it");
        Assert.Empty(YouTube.Asked);
    }

    [Fact]
    public async Task A_note_that_appears_after_one_could_not_be_written_is_not_the_imports_own()
    {
        SkipUnlessPermissionsHold();
        const string Mine = "---\nvideomatic_id: BaOAjmj1Sdk\n---\nMy own words.\n";
        var held = YouTube.HoldsNext();
        var video = await Library.Submit(Id);
        await Wait.Until(() => YouTube.Asked.Count > 0, "the details Job to start");
        YouTube.RefusesNext("Private video.");
        SetMode(Vault.At("Videomatic/Videos"), UnixFileMode.UserRead | UnixFileMode.UserExecute);
        held.SetResult(FakeProvider.Details("How Tides Really Work"));
        await Library.WaitFor(video, now => now.Jobs is [{ State: "Waiting" }], "the Job to wait");

        await Vault.Write("Mine.md", Mine);
        SetMode(Vault.At("Videomatic/Videos"), Everything);
        Time.Skip(TimeSpan.FromMinutes(2));
        await Library.WaitForFailed(video);

        Assert.Equal(Mine, await File.ReadAllTextAsync(Vault.At("Mine.md"), Cancellation));
    }

    [Fact]
    public async Task Youtube_is_left_a_moment_even_after_the_vault_got_in_the_way()
    {
        await StopApp();
        Workers.PauseAtLeast = TimeSpan.FromSeconds(5);
        Workers.PauseAtMost = TimeSpan.FromSeconds(10);
        StartApp();
        var held = YouTube.HoldsNext();
        var video = await Library.Submit(Id);
        await Wait.Until(() => YouTube.Asked.Count > 0, "the details Job to start");
        Vault.Disconnect();
        held.SetResult(FakeProvider.Details("How Tides Really Work"));
        await Library.WaitFor(video, now => now.Jobs is [{ State: "Waiting" }], "the Job to wait");

        Vault.Reconnect();
        Time.Skip(TimeSpan.FromSeconds(2));
        await Wait.AWhile();
        Assert.Single(YouTube.Asked);

        Time.Skip(TimeSpan.FromMinutes(2));
        await Library.WaitForNote(video);
    }

    [Fact]
    public async Task A_video_about_to_fail_when_the_folder_goes_is_imported_again()
    {
        await StopApp();
        // Events are then delivered only when something is saved, so the folder is noticed first.
        Workers.EventCheck = TimeSpan.FromHours(1);
        StartApp();
        await Database.Run(ConnectionString, """
            CREATE FUNCTION refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'away'; END $$;
            CREATE TRIGGER refuse_success BEFORE UPDATE ON "Jobs"
                FOR EACH ROW WHEN (NEW."State" = 'Succeeded') EXECUTE FUNCTION refuse();
            """);
        var video = await Library.Submit(Id);
        await Vault.WaitForNote($"Videomatic/Videos/Video {Id}.md");
        await StopApp();
        await Database.Run(ConnectionString, """
            DROP TRIGGER refuse_success ON "Jobs";
            UPDATE "Jobs" SET "State" = 'Running', "Attempts" = 3,
                "LeaseToken" = gen_random_uuid(), "LeaseUntil" = now() + interval '1 hour';
            """);
        StartApp();
        Vault.Disconnect();
        Time.Skip(TimeSpan.FromHours(2));
        await Library.WaitFor(video, now => now.Jobs is [{ State: "Failed" }], "the Job to give up");
        await Wait.AWhile();

        Vault.Reconnect();
        Directory.Delete(Vault.At("Videomatic"), recursive: true);

        var done = await Library.WaitForNote(video);
        await Wait.AWhile();
        Assert.Equal("Importing", (await Library.Get(video)).State);
        Assert.Equal(1, done.Jobs[0].Attempt);
        Assert.True(Vault.Has($"Videomatic/Videos/Video {Id}.md"));
    }

    private static void SkipUnlessPermissionsHold()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Permissions are set the Unix way here.");
        Assert.SkipWhen(Environment.IsPrivilegedProcess, "Root reads and writes wherever it likes.");
    }

    private static void SetMode(string path, UnixFileMode mode)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, mode);
        }
    }
}
