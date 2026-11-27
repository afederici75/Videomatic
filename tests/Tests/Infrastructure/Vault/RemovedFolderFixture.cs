namespace Videomatic.Tests.Infrastructure.Vault;

public sealed class RemovedFolderFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private const string First = "BaOAjmj1Sdk";
    private const string Second = "-aOAjmj1S_k";

    private static string Note(string id) => $"Videomatic/Videos/Video {id}.md";

    [Fact]
    public async Task A_removed_folder_is_created_again_and_its_videos_are_imported_again()
    {
        var first = await Library.Submit(First);
        var second = await Library.Submit(Second);
        await Library.WaitForNote(first);
        await Library.WaitForNote(second);

        Directory.Delete(Vault.At("Videomatic"), recursive: true);

        await Vault.WaitForNote(Note(First));
        await Vault.WaitForNote(Note(Second));
        await Library.WaitForNote(second);
        Assert.Equal([First, Second, First, Second], YouTube.Asked);
        Assert.All(await Library.List(), video => Assert.Equal("Importing", video.State));
    }

    [Fact]
    public async Task Failed_videos_are_imported_again_too()
    {
        YouTube.RefusesNext("Private video.");
        var video = await Library.Submit(First);
        await Library.WaitForFailed(video);

        Directory.Delete(Vault.At("Videomatic"), recursive: true);

        await Vault.WaitForNote(Note(First));
        var done = await Library.WaitForNote(video);
        Assert.Equal(("Importing", null), (done.State, done.Reason));
    }

    [Fact]
    public async Task A_note_moved_elsewhere_in_the_vault_is_left_alone()
    {
        var moved = await Library.Submit(First);
        var stayed = await Library.Submit(Second);
        await Library.WaitForNote(moved);
        await Library.WaitForNote(stayed);
        Directory.CreateDirectory(Vault.At("Kept"));
        File.Move(Vault.At(Note(First)), Vault.At("Kept/Renamed.md"));

        Directory.Delete(Vault.At("Videomatic"), recursive: true);

        await Vault.WaitForNote(Note(Second));
        await Library.WaitForNote(stayed);
        Assert.Equal([First, Second, Second], YouTube.Asked);
        Assert.Equal([Note(Second)], Vault.Notes());
        Assert.True(Vault.Has("Kept/Renamed.md"));
    }

    [Fact]
    public async Task A_note_in_the_trash_does_not_count()
    {
        var video = await Library.Submit(First);
        await Library.WaitForNote(video);
        Directory.CreateDirectory(Vault.At(".trash"));
        File.Copy(Vault.At(Note(First)), Vault.At(".trash/Gone.md"));

        Directory.Delete(Vault.At("Videomatic"), recursive: true);

        await Vault.WaitForNote(Note(First));
        Assert.Equal(2, YouTube.Asked.Count);
    }

    [Fact]
    public async Task A_folder_removed_while_the_app_was_stopped_is_noticed_at_the_start()
    {
        var video = await Library.Submit(First);
        await Library.WaitForNote(video);
        await StopApp();
        Directory.Delete(Vault.At("Videomatic"), recursive: true);

        StartApp();

        await Vault.WaitForNote(Note(First));
        Assert.Equal(2, YouTube.Asked.Count);
    }

    [Fact]
    public async Task The_videos_are_submitted_before_the_folder_is_created()
    {
        var video = await Library.Submit(First);
        await Library.WaitForNote(video);
        // The submissions cannot be saved, as when the app stops in the middle of making them.
        await Database.Run(ConnectionString, """
            CREATE FUNCTION refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'away'; END $$;
            CREATE TRIGGER refuse_submissions BEFORE INSERT ON "OutboxMessages" EXECUTE FUNCTION refuse();
            """);

        Directory.Delete(Vault.At("Videomatic"), recursive: true);
        await Wait.AWhile();
        Assert.False(Directory.Exists(Vault.At("Videomatic")));

        await Database.Run(ConnectionString, """DROP TRIGGER refuse_submissions ON "OutboxMessages" """);
        await Vault.WaitForNote(Note(First));
    }

    [Fact]
    public async Task A_missing_folder_does_not_put_the_vault_out_of_reach()
    {
        Directory.Delete(Vault.At("Videomatic"), recursive: true);

        await Wait.Until(() => Directory.Exists(Vault.At("Videomatic/Videos")), "the folder to be created");
        await Library.WaitForNote(await Library.Submit(First));
    }

    [Fact]
    public async Task Removing_only_the_notes_folder_creates_it_again_and_imports_nothing()
    {
        var video = await Library.Submit(First);
        await Library.WaitForNote(video);

        Directory.Delete(Vault.At("Videomatic/Videos"), recursive: true);
        await Wait.Until(() => Directory.Exists(Vault.At("Videomatic/Videos")), "the folder to be created");
        await Wait.AWhile();

        Assert.Single(YouTube.Asked);
        Assert.Empty(Vault.Notes());
    }
}
