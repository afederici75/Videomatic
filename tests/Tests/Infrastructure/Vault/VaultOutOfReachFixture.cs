namespace Videomatic.Tests.Infrastructure.Vault;

public sealed class VaultOutOfReachFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private const string Id = "BaOAjmj1Sdk";

    [Fact]
    public async Task A_job_waits_without_using_an_attempt_and_the_list_says_why()
    {
        Vault.Disconnect();

        var video = await Library.Submit(Id);
        var waiting = await Library.WaitFor(video, now => now.Jobs.Count == 1 && now.Reason is not null, "a reason");
        await Wait.AWhile();

        var reason = $"The Vault at {Vault.Path} cannot be reached: there is no folder there.";
        Assert.Equal(reason, waiting.Reason);
        Assert.Equal(("Waiting", 0), (waiting.Jobs[0].State, waiting.Jobs[0].Attempt));
        Assert.Equal(reason, Assert.Single(await Library.List()).Reason);
        Assert.Empty(YouTube.Asked);
        Assert.False(Directory.Exists(Vault.Path));

        Vault.Reconnect();
        var done = await Library.WaitForNote(video);
        Assert.Equal(1, done.Jobs[0].Attempt);
    }

    [Fact]
    public async Task A_folder_without_obsidians_own_is_not_taken_for_the_vault()
    {
        Directory.Delete(Vault.At(".obsidian"));
        Directory.Delete(Vault.At("Videomatic"), recursive: true);

        var video = await Library.Submit(Id);
        var waiting = await Library.WaitFor(video, now => now.Reason is not null, "a reason");
        await Wait.AWhile();

        Assert.Contains("it has no .obsidian folder", waiting.Reason);
        Assert.Empty(Directory.EnumerateFileSystemEntries(Vault.Path));
    }

    [Fact]
    public async Task A_vault_that_goes_while_a_job_runs_costs_no_attempt()
    {
        var held = YouTube.HoldsNext();
        var video = await Library.Submit(Id);
        await Wait.Until(() => YouTube.Asked.Count > 0, "the details Job to start");

        Vault.Disconnect();
        held.SetResult(FakeProvider.Details("How Tides Really Work"));
        var waiting = await Library.WaitFor(video, now => now.Jobs is [{ State: "Waiting" }], "the Job to wait");

        Assert.Equal(0, waiting.Jobs[0].Attempt);
        Assert.Contains($"The Vault at {Vault.Path} cannot be reached", waiting.Reason);
        Vault.Reconnect();
        Time.Skip(TimeSpan.FromSeconds(1));
        Assert.Equal(1, (await Library.WaitForNote(video)).Jobs[0].Attempt);
    }

    [Fact]
    public async Task A_vault_that_cannot_be_written_to_is_out_of_reach()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Permissions are set the Unix way here.");
            return;
        }

        Assert.SkipWhen(Environment.IsPrivilegedProcess, "Root writes wherever it likes.");
        var notes = Vault.At("Videomatic/Videos");
        File.SetUnixFileMode(notes, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            var video = await Library.Submit(Id);
            var waiting = await Library.WaitFor(video, now => now.Reason is not null && now.Jobs.Count == 1, "a reason");

            Assert.Contains($"The Vault at {Vault.Path} cannot be reached", waiting.Reason);
            Assert.Equal(0, waiting.Jobs[0].Attempt);
        }
        finally
        {
            File.SetUnixFileMode(
                notes, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Fact]
    public async Task A_removed_folder_waits_while_part_of_the_vault_cannot_be_read()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Permissions are set the Unix way here.");
            return;
        }

        Assert.SkipWhen(Environment.IsPrivilegedProcess, "Root reads whatever it likes.");
        var locked = Directory.CreateDirectory(Vault.At("Locked")).FullName;
        File.SetUnixFileMode(locked, UnixFileMode.None);
        try
        {
            Directory.Delete(Vault.At("Videomatic"), recursive: true);

            var video = await Library.Submit(Id);
            var waiting = await Library.WaitFor(
                video, now => now.Jobs.Count == 1 && now.Reason?.Contains("Locked", StringComparison.Ordinal) == true,
                "a reason naming the folder");
            await Wait.AWhile();

            Assert.Contains($"The Vault at {Vault.Path} cannot be reached", waiting.Reason);
            Assert.False(Directory.Exists(Vault.At("Videomatic")));
        }
        finally
        {
            File.SetUnixFileMode(
                locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        await Vault.WaitForNote($"Videomatic/Videos/Video {Id}.md");
    }

    [Fact]
    public async Task No_video_with_a_note_is_failed_until_the_note_is_removed()
    {
        var note = $"Videomatic/Videos/Video {Id}.md";
        await Database.Run(ConnectionString, """
            CREATE FUNCTION refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'away'; END $$;
            CREATE TRIGGER refuse_success BEFORE UPDATE ON "Jobs"
                FOR EACH ROW WHEN (NEW."State" = 'Succeeded') EXECUTE FUNCTION refuse();
            """);
        var video = await Library.Submit(Id);
        await Vault.WaitForNote(note);
        await StopApp();
        await Database.Run(ConnectionString, """
            DROP TRIGGER refuse_success ON "Jobs";
            UPDATE "Jobs" SET "State" = 'Running', "Attempts" = 3,
                "LeaseToken" = gen_random_uuid(), "LeaseUntil" = now() - interval '1 second';
            """);
        // The app starts only with a Vault, so it is taken away once the app is up and before
        // the Job is given up.
        await Database.Run(ConnectionString, """UPDATE "Jobs" SET "LeaseUntil" = now() + interval '1 hour'""");
        StartApp();
        Vault.Disconnect();
        Time.Skip(TimeSpan.FromHours(2));

        var waiting = await Library.WaitFor(video, now => now.Jobs is [{ State: "Failed" }], "the Job to give up");
        await Wait.AWhile();

        Assert.Equal("Importing", (await Library.Get(video)).State);
        Assert.Contains($"The Vault at {Vault.Path} cannot be reached", (await Library.Get(video)).Reason);
        Vault.Reconnect();
        await Library.WaitForFailed(video);
        Assert.False(Vault.Has(note));
        Assert.Equal("The last attempt stopped without finishing.", waiting.Jobs[0].Error);
    }

    [Fact]
    public async Task The_health_check_fails_while_the_vault_is_out_of_reach()
    {
        using var client = App.CreateAnonymousClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health", Cancellation)).StatusCode);

        Vault.Disconnect();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/health", Cancellation)).StatusCode);
    }
}
