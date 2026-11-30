using Microsoft.Extensions.DependencyInjection;
using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel.CQRS;

namespace Videomatic.Tests.Application.Videos;

public sealed class DetailsJobWorkerFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private readonly StoppedClock _clock = new();

    protected override bool RunsJobs => true;

    [Fact]
    public async Task A_submitted_video_gets_a_bare_note_named_by_its_id()
    {
        var id = await SubmitAsync("BaOAjmj1Sdk");

        var video = await WaitForAsync(id, video => video.State == VideoState.DetailsFetched);

        Assert.Equal(new NoteLocation(Note), video.NoteLocation);
        Assert.Equal(
            "---\nvideomatic_id: \"BaOAjmj1Sdk\"\n---\n",
            await File.ReadAllTextAsync(Vault.At(Note), Cancellation));
        Assert.Equal([Vault.At(Note)], Directory.GetFileSystemEntries(Vault.At("Videomatic/Videos")));
        Assert.Equal((JobState.Succeeded, 1), (Details(video).State, Details(video).Attempts));
        Assert.Equal("videomatic", video.UpdatedBy);
        Assert.DoesNotContain(Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task A_note_that_cannot_be_written_uses_an_attempt_and_leaves_what_is_there()
    {
        await WriteInThePlaceOfTheNoteAsync();
        var before = _clock.Now;

        var id = await SubmitAsync("BaOAjmj1Sdk");
        var video = await WaitForAsync(id, video => Details(video).LastError is not null);

        var details = Details(video);
        Assert.Equal((JobState.Waiting, 1), (details.State, details.Attempts));
        Assert.Contains("already exists", details.LastError);
        Assert.InRange(details.EarliestStart, before.AddMinutes(1), _clock.Now.AddMinutes(1));
        Assert.Equal((VideoState.Submitted, null), (video.State, video.NoteLocation));
        Assert.Equal("Mine", await File.ReadAllTextAsync(Vault.At(Note), Cancellation));
        Assert.Equal([Vault.At(Note)], Directory.GetFileSystemEntries(Vault.At("Videomatic/Videos")));
        // An attempt that will be tried again is a warning, not a crash.
        Assert.Contains(
            Logs.Entries,
            entry => entry.Level == LogLevel.Warning
                && entry.Message.StartsWith("Finished FetchDetailsCommand with Error", StringComparison.Ordinal));
        Assert.DoesNotContain(Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task The_video_that_has_waited_longest_goes_first()
    {
        // Neither is due until the clock has moved past both.
        var later = new StoppedClock();
        later.Advance(TimeSpan.FromMinutes(2));
        var sooner = new StoppedClock();
        sooner.Advance(TimeSpan.FromMinutes(1));
        var second = await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), later));
        var first = await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "dQw4w9WgXcQ"), sooner));

        _clock.Advance(TimeSpan.FromMinutes(3));
        await WaitForAsync(first, video => video.State == VideoState.DetailsFetched);
        await WaitForAsync(second, video => video.State == VideoState.DetailsFetched);

        Assert.Equal(
            [$"(VideoId {first})", $"(VideoId {second})"],
            Logs.Entries
                .Where(entry => entry.Message.StartsWith("Started FetchDetailsCommand", StringComparison.Ordinal))
                .Select(entry => entry.Message[entry.Message.IndexOf('(', StringComparison.Ordinal)..]));
    }

    [Fact]
    public async Task Another_video_gets_its_note_while_a_failed_one_waits()
    {
        await WriteInThePlaceOfTheNoteAsync();
        var failing = await SubmitAsync("BaOAjmj1Sdk");
        await WaitForAsync(failing, video => Details(video).LastError is not null);

        var other = await SubmitAsync("dQw4w9WgXcQ");
        await WaitForAsync(other, video => video.State == VideoState.DetailsFetched);

        Assert.Equal(1, Details(await ReadAsync(failing)).Attempts);
    }

    [Fact]
    public async Task A_failed_attempt_is_followed_by_another_once_its_time_comes()
    {
        await WriteInThePlaceOfTheNoteAsync();
        var id = await SubmitAsync("BaOAjmj1Sdk");
        await WaitForAsync(id, video => Details(video).LastError is not null);
        File.Delete(Vault.At(Note));

        _clock.Advance(TimeSpan.FromMinutes(1));
        var video = await WaitForAsync(id, video => video.State == VideoState.DetailsFetched);

        Assert.Equal((2, null), (Details(video).Attempts, Details(video).LastError));
    }

    protected override void Register(IServiceCollection services) => services.AddSingleton<TimeProvider>(_clock);

    private const string Note = "Videomatic/Videos/BaOAjmj1Sdk.md";

    private static Job Details(Video video) => video.Jobs.Single(job => job.Kind == JobKind.Details);

    // A file where the note would go, which is never written over.
    private async Task WriteInThePlaceOfTheNoteAsync()
    {
        Directory.CreateDirectory(Vault.At("Videomatic/Videos"));
        await File.WriteAllTextAsync(Vault.At(Note), "Mine", Cancellation);
    }

    private async Task<VideoId> SubmitAsync(string address)
    {
        using var client = App.CreateClient(AccessToken);
        var response = await client.PostAsJsonAsync("/videos", new { address }, Cancellation);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SubmitVideoResponse>(Cancellation))!.Id;
    }

    private async Task<Video> ReadAsync(VideoId id)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IReadRepository<Video>>();
        return (await videos.GetByIdAsync(id, Cancellation))!;
    }

    private async Task<Video> WaitForAsync(VideoId id, Func<Video, bool> condition)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(10));
        var video = await ReadAsync(id);
        while (!condition(video))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), limit.Token);
            // The worker waits by this clock, so it looks again only as the clock moves.
            _clock.Advance(TimeSpan.FromMilliseconds(100));
            video = await ReadAsync(id);
        }

        return video;
    }
}
