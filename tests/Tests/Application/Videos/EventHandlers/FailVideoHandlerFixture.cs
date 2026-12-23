using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.Application.Videos.EventHandlers;

/// <summary>A Job that gives up stops the Import: its note goes, and then the Video is Failed.</summary>
[Collection(AloneCollection.Name)]
public sealed class FailVideoHandlerFixture(PostgresContainer postgres) : OutboxTest(postgres)
{
    private readonly StoppedClock _clock = new();

    [Fact]
    public async Task A_video_whose_job_gave_up_loses_its_note_and_is_failed_with_the_reason()
    {
        var id = await AddWithNoteAsync();

        await ChangeAsync(id, video =>
        {
            video.JobClaimed(JobKind.Download, _clock);
            video.JobGaveUp(JobKind.Download, "Private video.", _clock);
        });
        var video = await WaitForAsync(id, video => video.State == VideoState.Failed);

        Assert.Equal(("Private video.", null), (video.FailureReason, video.NoteLocation));
        Assert.False(File.Exists(Vault.At(Note)));
    }

    [Fact]
    public async Task A_video_without_a_note_leaves_an_older_one_where_it_is()
    {
        await WriteNoteAsync();
        var id = await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), _clock));

        await ChangeAsync(id, video =>
        {
            video.JobClaimed(JobKind.Details, _clock);
            video.JobGaveUp(JobKind.Details, "Private video.", _clock);
        });
        var video = await WaitForAsync(id, video => video.State == VideoState.Failed);

        Assert.Equal("Private video.", video.FailureReason);
        Assert.True(File.Exists(Vault.At(Note)));
    }

    [Fact]
    public async Task A_note_already_gone_does_not_stop_the_video_failing()
    {
        var id = await AddWithNoteAsync();
        File.Delete(Vault.At(Note));

        await ChangeAsync(id, video =>
        {
            video.JobClaimed(JobKind.Download, _clock);
            video.JobGaveUp(JobKind.Download, "Private video.", _clock);
        });

        await WaitForAsync(id, video => video.State == VideoState.Failed);
    }

    [Fact]
    public async Task A_note_that_cannot_be_removed_keeps_the_video_from_failing()
    {
        var id = await AddWithNoteAsync();
        using var blocked = Vault.LimitRights(Notes, UnixFileMode.UserRead | UnixFileMode.UserExecute);

        await ChangeAsync(id, video =>
        {
            video.JobClaimed(JobKind.Download, _clock);
            video.JobGaveUp(JobKind.Download, "Private video.", _clock);
        });
        await WaitForEventsAsync(saved => saved.Any(e => e.Type.Contains("JobGaveUp", StringComparison.Ordinal)
            && e.Error is not null));

        var video = await ReadAsync(id);
        Assert.Equal(VideoState.DetailsFetched, video.State);
        Assert.True(File.Exists(Vault.At(Note)));
    }

    [Fact]
    public async Task A_vault_that_cannot_be_reached_keeps_the_video_from_failing()
    {
        var id = await AddWithNoteAsync();
        Directory.Delete(Vault.At(".obsidian"));
        Directory.Delete(Vault.At("Videomatic"), recursive: true);

        await ChangeAsync(id, video =>
        {
            video.JobClaimed(JobKind.Download, _clock);
            video.JobGaveUp(JobKind.Download, "Private video.", _clock);
        });
        await WaitForEventsAsync(saved => saved.Any(e => e.Type.Contains("JobGaveUp", StringComparison.Ordinal)
            && e.Error is not null));

        Assert.Equal(VideoState.DetailsFetched, (await ReadAsync(id)).State);
    }

    [Fact]
    public async Task A_job_given_up_before_the_video_was_submitted_again_changes_nothing()
    {
        var id = await AddWithNoteAsync();

        await ChangeAsync(id, video =>
        {
            video.JobClaimed(JobKind.Download, _clock);
            video.JobGaveUp(JobKind.Download, "Private video.", _clock);
            video.ImportRestarted(_clock);
        });
        await WaitForEventsAsync(saved => saved.All(e => e.Status == "Succeeded"));

        Assert.Equal(VideoState.Submitted, (await ReadAsync(id)).State);
        Assert.True(File.Exists(Vault.At(Note)));
    }

    private const string Notes = "Videomatic/Videos";

    private const string Note = $"{Notes}/Tides.md";

    private async Task WriteNoteAsync()
    {
        Directory.CreateDirectory(Vault.At(Notes));
        await File.WriteAllTextAsync(Vault.At(Note), "My own words.", Cancellation);
    }

    // As the details Job leaves it.
    private async Task<VideoId> AddWithNoteAsync()
    {
        await WriteNoteAsync();
        var id = await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), _clock));
        await ChangeAsync(id, video =>
        {
            video.JobClaimed(JobKind.Details, _clock);
            video.DetailsFetched(FakeProvider.Details("Tides"), new NoteLocation(Note), _clock);
        });
        return id;
    }

    private async Task<Video> ReadAsync(VideoId id) => (await FindAsync(id))!;

    private async Task<Video> WaitForAsync(VideoId id, Func<Video, bool> condition)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(10));
        var video = await ReadAsync(id);
        while (!condition(video))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), limit.Token);
            video = await ReadAsync(id);
        }

        return video;
    }
}
