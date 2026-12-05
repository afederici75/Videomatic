using Ardalis.Result;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Videomatic.Application.Videos;
using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel.CQRS;

namespace Videomatic.Tests.Application.Videos.Services;

/// <summary>What becomes of a Job when the app stops, crashes or loses its database.</summary>
public sealed class JobWorkerRestartFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private readonly StoppedClock _clock = new();

    protected override bool RunsJobs => true;

    [Fact]
    public async Task A_job_left_running_by_a_crash_is_claimed_again_once_its_claim_runs_out()
    {
        var id = await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), _clock));
        // As a worker that crashed leaves it.
        await ChangeAsync(id, video => video.JobClaimed(JobKind.Details, _clock));

        _clock.Advance(TimeSpan.FromSeconds(50));
        await Task.Delay(TimeSpan.FromMilliseconds(300), Cancellation);
        Assert.Empty(YouTube.Asked);

        _clock.Advance(TimeSpan.FromSeconds(10));
        var video = await WaitForAsync(id, video => video.State == VideoState.DetailsFetched);

        Assert.Equal(2, Details(video).Attempts);
        Assert.DoesNotContain(Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task A_video_waits_while_a_crashed_job_holds_the_lane()
    {
        var crashed = await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), _clock));
        await ChangeAsync(crashed, video => video.JobClaimed(JobKind.Details, _clock));
        var waiting = await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "dQw4w9WgXcQ"), _clock));

        _clock.Advance(TimeSpan.FromSeconds(30));
        await Task.Delay(TimeSpan.FromMilliseconds(300), Cancellation);
        Assert.Empty(YouTube.Asked);

        _clock.Advance(TimeSpan.FromSeconds(30));
        await WaitForAsync(waiting, video => video.State == VideoState.DetailsFetched);
        Assert.Equal(["BaOAjmj1Sdk", "dQw4w9WgXcQ"], YouTube.Asked);
        Assert.DoesNotContain(Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task A_job_left_running_on_its_last_attempt_gives_up_and_its_video_fails()
    {
        // Its own, so that the worker, which waits by the app's clock, does not claim the Job meanwhile.
        var arranging = new StoppedClock();
        var id = await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), arranging));
        await ChangeAsync(id, video =>
        {
            video.JobClaimed(JobKind.Details, arranging);
            video.JobAttemptFailed(JobKind.Details, "No answer.", arranging);
            arranging.Advance(TimeSpan.FromMinutes(1));
            video.JobClaimed(JobKind.Details, arranging);
            video.JobAttemptFailed(JobKind.Details, "No answer.", arranging);
            arranging.Advance(TimeSpan.FromMinutes(5));
            video.JobClaimed(JobKind.Details, arranging);
        });

        _clock.Advance(TimeSpan.FromMinutes(7));
        var video = await WaitForAsync(id, video => video.State == VideoState.Failed);

        Assert.Equal((JobState.Failed, 3), (Details(video).State, Details(video).Attempts));
        Assert.Equal("The app stopped during the last attempt.", video.FailureReason);
        Assert.Empty(YouTube.Asked);
    }

    [Fact]
    public async Task A_running_job_keeps_its_claim_while_the_work_goes_on()
    {
        var held = YouTube.HoldsNext();
        var id = await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), _clock));
        await WaitForAsync(id, video => Details(video).State == JobState.Running);

        for (var step = 0; step < 12; step++)
        {
            _clock.Advance(TimeSpan.FromSeconds(10));
            await Task.Delay(TimeSpan.FromMilliseconds(50), Cancellation);
        }

        var running = await WaitForAsync(id, video => Details(video).LeaseUntil > _clock.Now);
        held.SetResult(FakeProvider.Details("Tides"));
        var video = await WaitForAsync(id, video => video.State == VideoState.DetailsFetched);

        Assert.Equal(1, Details(running).Attempts);
        Assert.Equal(1, Details(video).Attempts);
        Assert.Single(YouTube.Asked);
    }

    [Fact]
    public async Task A_normal_shutdown_hands_the_attempt_back_and_the_job_carries_on_at_the_next_start()
    {
        YouTube.HoldsNext();
        var id = await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), _clock));
        await WaitForAsync(id, video => Details(video).State == JobState.Running);
        await Wait.UntilAsync(() => YouTube.Asked.Count == 1);

        await App.DisposeAsync();
        Assert.Equal(("Waiting", 0, true), await SavedDetailsJobAsync());

        await RestartApp();
        var video = await WaitForAsync(id, video => video.State == VideoState.DetailsFetched);

        Assert.Equal(1, Details(video).Attempts);
        Assert.DoesNotContain(Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task A_provider_stopped_by_ctrl_c_before_the_app_hands_the_attempt_back()
    {
        YouTube.InterruptedNext();
        var id = await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), _clock));

        var video = await WaitForAsync(id, video => video.State == VideoState.DetailsFetched);

        Assert.Equal((1, null), (Details(video).Attempts, Details(video).LastError));
        Assert.Equal(2, YouTube.Asked.Count);
    }

    [Fact]
    public async Task A_provider_stopped_by_the_same_ctrl_c_as_the_app_hands_the_attempt_back()
    {
        YouTube.InterruptedWithTheAppNext();
        var id = await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), _clock));
        await WaitForAsync(id, video => Details(video).State == JobState.Running);
        await Wait.UntilAsync(() => YouTube.Asked.Count == 1);

        await App.DisposeAsync();

        Assert.Equal(("Waiting", 0, true), await SavedDetailsJobAsync());
    }

    [Fact]
    public async Task A_failed_attempt_is_recorded_once_the_database_is_back()
    {
        var held = YouTube.HoldsNext();
        var id = await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), _clock));
        await WaitForAsync(id, video => Details(video).State == JobState.Running);
        await Wait.UntilAsync(() => YouTube.Asked.Count == 1);

        await AllowConnectionsAsync(false);
        held.SetResult(Result.Error("No answer."));
        await Wait.UntilAsync(() =>
        {
            // The worker waits by this clock between tries.
            _clock.Advance(TimeSpan.FromSeconds(1));
            return Logs.Entries.Count(IsRetry) >= 2;
        });
        await AllowConnectionsAsync(true);

        var video = await WaitForAsync(id, video => Details(video).State == JobState.Waiting);
        Assert.Equal(1, Details(video).Attempts);
        Assert.NotNull(Details(video).LastError);
        Assert.Single(YouTube.Asked);
    }

    protected override void Register(IServiceCollection services) => services.AddSingleton<TimeProvider>(_clock);

    private static Job Details(Video video) => video.Jobs.Single(job => job.Kind == JobKind.Details);

    private static bool IsRetry(RecordedLog entry) =>
        entry.Message.Contains("will be saved again", StringComparison.Ordinal);

    // Closes the app's database to new connections, and ends those open, as a database that went away.
    private async Task AllowConnectionsAsync(bool allow)
    {
        var name = new NpgsqlConnectionStringBuilder(ConnectionString).Database;
        var admin = new NpgsqlConnectionStringBuilder(ConnectionString) { Database = "postgres", Pooling = false };
        await using var database = NpgsqlDataSource.Create(admin.ConnectionString);
        await using var command = database.CreateCommand(allow
            ? $"""ALTER DATABASE "{name}" WITH ALLOW_CONNECTIONS true"""
            : $"""
               ALTER DATABASE "{name}" WITH ALLOW_CONNECTIONS false;
               SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '{name}';
               """);
        await command.ExecuteNonQueryAsync(Cancellation);
    }

    // Read without the app, which may be stopped.
    private async Task<(string State, int Attempts, bool NoError)> SavedDetailsJobAsync()
    {
        await using var database = NpgsqlDataSource.Create(ConnectionString);
        await using var command = database.CreateCommand(
            """SELECT "State", "Attempts", "LastError" IS NULL FROM "Jobs" WHERE "Kind" = 'Details'""");
        await using var rows = await command.ExecuteReaderAsync(Cancellation);
        await rows.ReadAsync(Cancellation);
        return (rows.GetString(0), rows.GetInt32(1), rows.GetBoolean(2));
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
