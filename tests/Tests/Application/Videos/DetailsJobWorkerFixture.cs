using Microsoft.Extensions.DependencyInjection;
using Videomatic.Application.Videos;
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
    public async Task A_submitted_video_gets_a_note_with_its_details()
    {
        YouTube.Answers(new VideoDetails(
            "How Tides Really Work", "Kitchen Table Science", new DateOnly(2026, 10, 14), TimeSpan.FromSeconds(724)));

        var id = await SubmitAsync("BaOAjmj1Sdk");

        var video = await WaitForAsync(id, video => video.State == VideoState.DetailsFetched);

        Assert.Equal(new NoteLocation(Note), video.NoteLocation);
        Assert.Equal(
            """
            ---
            videomatic_id: "BaOAjmj1Sdk"
            title: "How Tides Really Work"
            url: "https://www.youtube.com/watch?v=BaOAjmj1Sdk"
            channel: "Kitchen Table Science"
            uploaded: 2026-10-14
            duration: "12:04"
            tags:
              - youtube
            ---

            # How Tides Really Work

            ## My notes


            ## Transcript

            """,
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
    public async Task A_video_whose_details_cannot_be_fetched_uses_an_attempt_and_gets_no_note()
    {
        YouTube.FailsNext("The video is live.");

        var id = await SubmitAsync("BaOAjmj1Sdk");
        var video = await WaitForAsync(id, video => Details(video).LastError is not null);

        Assert.Equal((JobState.Waiting, 1), (Details(video).State, Details(video).Attempts));
        Assert.Equal("The video is live.", Details(video).LastError);
        Assert.Equal((VideoState.Submitted, null), (video.State, video.NoteLocation));
        Assert.Empty(Directory.GetFileSystemEntries(Vault.At("Videomatic/Videos")));
    }

    [Fact]
    public async Task The_next_video_starts_five_seconds_after_the_one_before_started()
    {
        await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), _clock));
        await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "dQw4w9WgXcQ"), _clock));
        _clock.Advance(TimeSpan.FromSeconds(1));
        await Logs.WaitForAsync(entries => entries.Any(FirstAttemptFinished));

        _clock.Advance(TimeSpan.FromMilliseconds(4900));
        // Long enough for a worker that did not wait to have asked.
        await Task.Delay(TimeSpan.FromMilliseconds(300), Cancellation);
        Assert.Single(YouTube.Asked);
        _clock.Advance(TimeSpan.FromMilliseconds(100));

        await WaitUntilAsync(() => YouTube.Asked.Count == 2);
    }

    [Fact]
    public async Task A_video_that_took_five_seconds_or_more_is_followed_at_once()
    {
        var held = YouTube.HoldsNext();
        await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), _clock));
        await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "dQw4w9WgXcQ"), _clock));
        _clock.Advance(TimeSpan.FromSeconds(1));
        await WaitUntilAsync(() => YouTube.Asked.Count == 1);

        _clock.Advance(TimeSpan.FromSeconds(5));
        held.SetResult(FakeProvider.Details("Tides"));

        // Without the clock moving again.
        await WaitUntilAsync(() => YouTube.Asked.Count == 2);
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

    [Fact]
    public async Task The_log_says_each_attempt_as_it_starts_and_ends()
    {
        await WriteInThePlaceOfTheNoteAsync();
        var id = await SubmitAsync("BaOAjmj1Sdk");
        await WaitForAsync(id, video => Details(video).LastError is not null);
        File.Delete(Vault.At(Note));
        _clock.Advance(TimeSpan.FromMinutes(1));
        await WaitForAsync(id, video => video.State == VideoState.DetailsFetched);
        await Logs.WaitForAsync(
            entries => entries.Any(entry => entry.Message.StartsWith("Finished attempt 2", StringComparison.Ordinal)));

        var job = $"Job {Details(await ReadAsync(id)).Id} of Video {id} (YouTube BaOAjmj1Sdk)";
        var attempts = Logs.Entries
            .Where(entry => entry.Message.Contains($" {job}", StringComparison.Ordinal)
                && entry.Message.Contains("ttempt ", StringComparison.Ordinal)
                && entry.Category.EndsWith("DetailsJobWorker", StringComparison.Ordinal))
            .ToList();
        Assert.Equal(
            [LogLevel.Information, LogLevel.Warning, LogLevel.Information, LogLevel.Information],
            attempts.Select(entry => entry.Level));
        Assert.Equal($"Started attempt 1 of {job}", attempts[0].Message);
        Assert.StartsWith($"Attempt 1 of {job} failed after ", attempts[1].Message);
        Assert.Contains("and will be tried again: ", attempts[1].Message);
        Assert.Contains("already exists", attempts[1].Message);
        Assert.Equal($"Started attempt 2 of {job}", attempts[2].Message);
        Assert.StartsWith($"Finished attempt 2 of {job} in ", attempts[3].Message);
        // What the command logs says which attempt it was part of.
        var commands = Logs.Entries
            .Where(entry => entry.Message.StartsWith("Started FetchDetailsCommand", StringComparison.Ordinal));
        Assert.Equal(
            [1, 2],
            commands.Select(entry => entry.Values.Single(value => value.Key == "Attempt").Value));
    }

    [Fact]
    public async Task A_job_that_gives_up_is_logged_as_an_error()
    {
        await WriteInThePlaceOfTheNoteAsync();
        var id = await SubmitAsync("BaOAjmj1Sdk");
        await WaitForAsync(id, video => Details(video).Attempts == 1 && Details(video).LastError is not null);
        _clock.Advance(TimeSpan.FromMinutes(1));
        await WaitForAsync(id, video => Details(video) is { Attempts: 2, State: JobState.Waiting });
        _clock.Advance(TimeSpan.FromMinutes(5));
        await WaitForAsync(id, video => Details(video).State == JobState.Failed);

        var error = Assert.Single(Logs.Entries, entry => entry.Level >= LogLevel.Error);
        Assert.StartsWith("Attempt 3 of Job ", error.Message);
        Assert.Contains("and the Job gave up: ", error.Message);
        Assert.Contains("already exists", error.Message);
    }

    protected override void Register(IServiceCollection services) => services.AddSingleton<TimeProvider>(_clock);

    private const string Note = "Videomatic/Videos/BaOAjmj1Sdk.md";

    private static Job Details(Video video) => video.Jobs.Single(job => job.Kind == JobKind.Details);

    private static bool FirstAttemptFinished(RecordedLog entry) =>
        entry.Message.StartsWith("Finished attempt 1 ", StringComparison.Ordinal);

    // Waits without moving the clock.
    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(10));
        while (!condition())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), limit.Token);
        }
    }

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
