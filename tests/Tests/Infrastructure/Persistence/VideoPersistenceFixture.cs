using Ardalis.Specification;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.Events;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.Infrastructure.Persistence;
using Videomatic.SharedKernel;
using Videomatic.SharedKernel.CQRS;
using Videomatic.SharedKernel.Events;
using static Videomatic.Tests.Support.VideoAssert;

namespace Videomatic.Tests.Infrastructure.Persistence;

/// <summary>What a Video remembers is still there when it is read again.</summary>
public sealed class VideoPersistenceFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private const string Error = "The download was refused.";

    private static readonly ProviderVideoId ProviderId = new(Provider.YouTube, "BaOAjmj1Sdk");
    private static readonly ProviderVideoId OtherProviderId = new(Provider.YouTube, "dQw4w9WgXcQ");
    private static readonly NoteLocation Note = new("Videomatic/Videos/Tides.md");

    private static readonly VideoDetails Details = new(
        "How Tides Really Work", "Kitchen Table Science", new DateOnly(2026, 10, 14), TimeSpan.FromSeconds(724));

    private readonly StoppedClock _clock = new();

    [Fact]
    public async Task What_the_read_repository_loads_is_not_tracked()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));
        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IReadRepository<Video>>();
        var database = scope.ServiceProvider.GetRequiredService<VideomaticDbContext>();

        await videos.GetByIdAsync(id, Cancellation);
        await videos.FirstOrDefaultAsync(new AllVideos(), Cancellation);
        await videos.ListAsync(Cancellation);
        await videos.ListAsync(new AllVideos(), Cancellation);
        await foreach (var _ in videos.AsAsyncEnumerable(new AllVideos()))
        {
        }

        Assert.Empty(database.ChangeTracker.Entries());
    }

    [Fact]
    public async Task A_new_video_is_read_back_with_no_note_location()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));

        var video = await ReadAsync(id);

        Assert.Equal(VideoState.Submitted, video.State);
        Assert.Null(video.NoteLocation);
        Assert.Null(video.Details);
    }

    [Fact]
    public async Task The_details_are_read_back()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));

        await ChangeAsync(id, FetchDetails);

        Assert.Equal(Details, (await ReadAsync(id)).Details);
    }

    [Fact]
    public async Task Details_with_only_a_title_are_read_back()
    {
        var onlyTitle = new VideoDetails("Tides", null, null, null);
        var id = await AddAsync(Video.Create(ProviderId, _clock));

        await ChangeAsync(id, video =>
        {
            video.JobClaimed(JobKind.Details, _clock);
            video.DetailsFetched(onlyTitle, Note, _clock);
        });

        Assert.Equal(onlyTitle, (await ReadAsync(id)).Details);
    }

    [Fact]
    public async Task A_failed_video_and_one_submitted_again_keep_their_details()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));
        await ChangeAsync(id, FetchDetails);
        await ChangeAsync(id, video =>
        {
            video.JobClaimed(JobKind.Download, _clock);
            video.JobGaveUp(JobKind.Download, Error, _clock);
            video.Failed();
        });
        Assert.Equal(Details, (await ReadAsync(id)).Details);

        await ChangeAsync(id, video => video.ImportRestarted(_clock));

        Assert.Equal(Details, (await ReadAsync(id)).Details);
    }

    [Fact]
    public async Task A_note_location_is_read_back()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));

        await ChangeAsync(id, FetchDetails);

        Assert.Equal(Note, (await ReadAsync(id)).NoteLocation);
    }

    [Fact]
    public async Task A_failure_keeps_the_reason_and_clears_the_note_location()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));
        await ChangeAsync(id, FetchDetails);

        await ChangeAsync(id, video =>
        {
            video.JobClaimed(JobKind.Download, _clock);
            video.JobGaveUp(JobKind.Download, Error, _clock);
            video.Failed();
        });

        var video = await ReadAsync(id);
        Assert.Equal((VideoState.Failed, Error), (video.State, video.FailureReason));
        Assert.Null(video.NoteLocation);
    }

    [Fact]
    public async Task A_saved_videos_events_carry_its_id()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));

        await ChangeAsync(id, video =>
        {
            var (details, download, transcription) = (
                SavedIdOf(video, JobKind.Details),
                SavedIdOf(video, JobKind.Download),
                SavedIdOf(video, JobKind.Transcription));

            FetchDetails(video);
            video.JobClaimed(JobKind.Download, _clock);
            video.AudioDownloaded(_clock);
            video.JobClaimed(JobKind.Transcription, _clock);
            video.Transcribed(_clock);
            video.ImportRestarted(_clock);

            Assert.Equal(
                [
                    new JobClaimedEvent(id, ProviderId, details),
                    new VideoDetailsFetchedEvent(id, ProviderId),
                    new JobClaimedEvent(id, ProviderId, download),
                    new AudioDownloadedEvent(id, ProviderId),
                    new JobClaimedEvent(id, ProviderId, transcription),
                    new VideoTranscribedEvent(id, ProviderId),
                    new VideoImportStartedEvent(id, ProviderId),
                ],
                EventsOf(video));
        });

        await ChangeAsync(id, video =>
        {
            var details = SavedIdOf(video, JobKind.Details);

            video.JobClaimed(JobKind.Details, _clock);
            video.JobReleased(JobKind.Details, null, _clock);
            video.JobClaimed(JobKind.Details, _clock);
            video.JobAttemptFailed(JobKind.Details, Error, _clock);
            _clock.Advance(TimeSpan.FromMinutes(1));
            video.JobClaimed(JobKind.Details, _clock);
            video.JobGaveUp(JobKind.Details, Error, _clock);
            video.Failed();
            video.Deleting(_clock);

            Assert.Equal(
                [
                    new JobClaimedEvent(id, ProviderId, details),
                    new JobReleasedEvent(id, ProviderId, details),
                    new JobClaimedEvent(id, ProviderId, details),
                    new JobAttemptFailedEvent(id, ProviderId, details),
                    new JobClaimedEvent(id, ProviderId, details),
                    new JobGaveUpEvent(id, ProviderId, details),
                    new VideoFailedEvent(id, ProviderId),
                    new VideoDeletingEvent(id, ProviderId),
                ],
                EventsOf(video));
        });

        await ChangeAsync(id, video =>
        {
            var delete = SavedIdOf(video, JobKind.Delete);

            video.JobClaimed(JobKind.Delete, _clock);
            video.Deleted();

            Assert.Equal(
                [new JobClaimedEvent(id, ProviderId, delete), new VideoDeletedEvent(id, ProviderId, null)], EventsOf(video));
        });
    }

    [Fact]
    public async Task A_new_videos_jobs_are_saved_with_it()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));

        var video = await ReadAsync(id);

        Assert.Equal(
            [
                (JobKind.Details, JobState.Waiting, _clock.Now),
                (JobKind.Download, JobState.Waiting, _clock.Now),
                (JobKind.Transcription, JobState.Waiting, _clock.Now),
            ],
            video.Jobs.OrderBy(job => job.Kind).Select(job => (job.Kind, job.State, job.EarliestStart)));
        Assert.All(video.Jobs, job => Assert.NotEqual(default, job.Id));
    }

    [Fact]
    public async Task All_a_running_job_holds_is_read_back()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));
        await ChangeAsync(id, video => video.JobClaimed(JobKind.Details, _clock));
        var started = _clock.Now;
        _clock.Advance(TimeSpan.FromSeconds(10));

        await ChangeAsync(id, video =>
        {
            video.JobLeaseRenewed(JobKind.Details, _clock);
            video.JobProgressReported(JobKind.Details, new JobProgress(40, "Asking YouTube."));
        });

        var job = await ReadJobAsync(id, JobKind.Details);
        Assert.Equal(
            (JobState.Running, 1, started, _clock.Now.AddMinutes(1), new JobProgress(40, "Asking YouTube.")),
            (job.State, job.Attempts, job.StartedOn, job.LeaseUntil, job.Progress));
        Assert.NotNull(job.UpdatedBy);
    }

    [Fact]
    public async Task Saving_a_jobs_progress_also_records_when_its_video_was_changed()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));
        await ChangeAsync(id, video => video.JobClaimed(JobKind.Details, _clock));
        var claimed = (await ReadAsync(id)).UpdatedOn;

        await ChangeAsync(id, video => ReportOrRenew(video, renewal: false));

        Assert.True((await ReadAsync(id)).UpdatedOn > claimed);
    }

    [Fact]
    public async Task How_a_failed_attempt_went_is_read_back()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));
        await ChangeAsync(id, video => video.JobClaimed(JobKind.Details, _clock));
        _clock.Advance(TimeSpan.FromSeconds(3));

        await ChangeAsync(id, video => video.JobAttemptFailed(JobKind.Details, Error, _clock));

        var job = await ReadJobAsync(id, JobKind.Details);
        Assert.Equal(
            (JobState.Waiting, _clock.Now.AddMinutes(1), TimeSpan.FromSeconds(3), Error),
            (job.State, job.EarliestStart, job.Duration, job.LastError));
        Assert.Null(job.LeaseUntil);
        Assert.Equal(new JobProgress(0, "Waiting"), job.Progress);
    }

    [Fact]
    public async Task Submitting_again_replaces_the_saved_jobs()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));
        var old = (await ReadAsync(id)).Jobs.Select(job => job.Id).ToList();

        await ChangeAsync(id, video => video.ImportRestarted(_clock));

        var jobs = (await ReadAsync(id)).Jobs;
        Assert.Equal(3, jobs.Count);
        Assert.Empty(jobs.Select(job => job.Id).Intersect(old));
    }

    [Fact]
    public async Task A_delete_adds_its_job_and_a_finished_one_removes_the_video_with_its_jobs()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));

        await ChangeAsync(id, video => video.Deleting(_clock));
        Assert.Equal(4, (await ReadAsync(id)).Jobs.Count);
        await FinishDeleteAsync(id, video =>
        {
            video.JobClaimed(JobKind.Delete, _clock);
            video.Deleted();
        });

        Assert.Null(await FindAsync(id));
        Assert.Equal(0L, await CountJobsAsync());
    }

    [Fact]
    public async Task A_listed_video_comes_with_its_jobs()
    {
        await AddAsync(Video.Create(ProviderId, _clock));

        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IReadRepository<Video>>();

        Assert.Equal(3, Assert.Single(await videos.ListAsync(Cancellation)).Jobs.Count);
    }

    [Fact]
    public async Task A_delete_loaded_before_the_details_were_saved_is_refused()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));
        await ChangeAsync(id, video => video.JobClaimed(JobKind.Details, _clock));
        await using var delete = await LoadAsync(id);
        await ChangeAsync(id, video => video.DetailsFetched(Details, Note, _clock));

        delete.Video.Deleting(_clock);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(delete.SaveAsync);
        var video = await ReadAsync(id);
        Assert.Equal((VideoState.DetailsFetched, Note), (video.State, video.NoteLocation));
        Assert.Equal(
            [JobState.Succeeded, JobState.Waiting, JobState.Waiting],
            video.Jobs.OrderBy(job => job.Kind).Select(job => job.State));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_result_loaded_before_a_delete_or_a_new_submission_is_refused(bool delete)
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));
        await ChangeAsync(id, video => video.JobClaimed(JobKind.Details, _clock));
        await using var worker = await LoadAsync(id);
        await ChangeAsync(id, video => DeleteOrSubmit(video, delete));

        worker.Video.DetailsFetched(Details, Note, _clock);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(worker.SaveAsync);
        var video = await ReadAsync(id);
        Assert.Equal(delete ? VideoState.Deleting : VideoState.Submitted, video.State);
        Assert.Null(video.NoteLocation);
        Assert.DoesNotContain(video.Jobs, job => job.State == JobState.Succeeded);
    }

    [Fact]
    public async Task A_claim_loaded_before_a_delete_is_refused()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));
        await using var worker = await LoadAsync(id);
        await ChangeAsync(id, video => video.Deleting(_clock));

        worker.Video.JobClaimed(JobKind.Details, _clock);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(worker.SaveAsync);
        Assert.Equal(JobState.Stopped, (await ReadJobAsync(id, JobKind.Details)).State);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_second_delete_or_new_submission_of_one_video_is_refused(bool delete)
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));
        await using var second = await LoadAsync(id);
        await ChangeAsync(id, video => DeleteOrSubmit(video, delete));
        var saved = await SavedJobIdsAsync(id);

        DeleteOrSubmit(second.Video, delete);

        // Its new Jobs are refused as second ones of their kinds, before the state is looked at.
        await Assert.ThrowsAsync<DbUpdateException>(second.SaveAsync);
        Assert.Equal(saved, await SavedJobIdsAsync(id));
    }

    [Fact]
    public async Task Submitting_a_submitted_video_again_records_who_changed_it_and_when()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));
        Assert.Null((await ReadAsync(id)).UpdatedOn);

        await ChangeAsync(id, video => video.ImportRestarted(_clock));

        var video = await ReadAsync(id);
        Assert.NotNull(video.UpdatedBy);
        Assert.NotNull(video.UpdatedOn);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_jobs_progress_or_lease_loaded_before_a_delete_is_refused(bool renewal)
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));
        await ChangeAsync(id, video => video.JobClaimed(JobKind.Details, _clock));
        await using var worker = await LoadAsync(id);
        await ChangeAsync(id, video => video.Deleting(_clock));
        // So that a renewal has a new time to save.
        _clock.Advance(TimeSpan.FromSeconds(10));

        ReportOrRenew(worker.Video, renewal);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(worker.SaveAsync);
        var job = await ReadJobAsync(id, JobKind.Details);
        Assert.Equal(
            (JobState.Stopped, (DateTimeOffset?)null, new JobProgress(0, "Stopped")),
            (job.State, job.LeaseUntil, job.Progress));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_result_loaded_before_progress_or_a_lease_was_saved_is_accepted(bool renewal)
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));
        await ChangeAsync(id, video => video.JobClaimed(JobKind.Details, _clock));
        await using var worker = await LoadAsync(id);
        _clock.Advance(TimeSpan.FromSeconds(10));
        await ChangeAsync(id, video => ReportOrRenew(video, renewal));

        worker.Video.DetailsFetched(Details, Note, _clock);
        await worker.SaveAsync();

        Assert.Equal(VideoState.DetailsFetched, (await ReadAsync(id)).State);
    }

    [Fact]
    public async Task A_failed_attempt_saved_over_later_progress_keeps_none_of_it()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));
        await ChangeAsync(id, video => video.JobClaimed(JobKind.Details, _clock));
        await using var worker = await LoadAsync(id);
        await ChangeAsync(id, video => ReportOrRenew(video, renewal: false));

        worker.Video.JobAttemptFailed(JobKind.Details, Error, _clock);
        await worker.SaveAsync();

        Assert.Equal(new JobProgress(0, "Waiting"), (await ReadJobAsync(id, JobKind.Details)).Progress);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_delete_loaded_before_progress_or_a_lease_was_saved_is_accepted(bool renewal)
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));
        await ChangeAsync(id, video => video.JobClaimed(JobKind.Details, _clock));
        await using var delete = await LoadAsync(id);
        _clock.Advance(TimeSpan.FromSeconds(10));
        await ChangeAsync(id, video => ReportOrRenew(video, renewal));

        delete.Video.Deleting(_clock);
        await delete.SaveAsync();

        var job = await ReadJobAsync(id, JobKind.Details);
        // The percentage is the one the Delete loaded, not one saved since.
        Assert.Equal(
            (JobState.Stopped, (DateTimeOffset?)null, new JobProgress(0, "Stopped")),
            (job.State, job.LeaseUntil, job.Progress));
    }

    [Fact]
    public async Task One_worker_saves_progress_a_lease_and_then_the_result()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));
        await using var worker = await LoadAsync(id);

        worker.Video.JobClaimed(JobKind.Details, _clock);
        await worker.SaveAsync();
        ReportOrRenew(worker.Video, renewal: false);
        await worker.SaveAsync();
        _clock.Advance(TimeSpan.FromSeconds(10));
        ReportOrRenew(worker.Video, renewal: true);
        await worker.SaveAsync();
        worker.Video.DetailsFetched(Details, Note, _clock);
        await worker.SaveAsync();

        Assert.Equal(VideoState.DetailsFetched, (await ReadAsync(id)).State);
    }

    [Fact]
    public async Task Saving_a_video_that_is_not_tracked_is_refused()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));
        var untracked = await ReadAsync(id);
        untracked.Deleting(_clock);
        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => videos.UpdateAsync(untracked, Cancellation));

        Assert.Equal(VideoState.Submitted, (await ReadAsync(id)).State);
    }

    [Fact]
    public async Task The_database_refuses_a_second_running_job_of_one_kind()
    {
        var first = await AddAsync(Video.Create(ProviderId, _clock));
        var second = await AddAsync(Video.Create(OtherProviderId, _clock));
        await ChangeAsync(first, video => video.JobClaimed(JobKind.Details, _clock));

        await Assert.ThrowsAsync<DbUpdateException>(
            () => ChangeAsync(second, video => video.JobClaimed(JobKind.Details, _clock)));
    }

    [Fact]
    public async Task A_refused_duplicate_leaves_nothing_behind_for_a_later_save()
    {
        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();
        await AddAsync(Video.Create(ProviderId, _clock));
        await Assert.ThrowsAsync<DuplicateException>(
            () => videos.AddAsync(Video.Create(ProviderId, _clock), Cancellation));

        await videos.AddAsync(Video.Create(OtherProviderId, _clock), Cancellation);

        Assert.Equal(2, await videos.CountAsync(Cancellation));
    }

    private static JobId SavedIdOf(Video video, JobKind kind)
    {
        var id = JobOf(video, kind).Id;
        Assert.NotEqual(default, id);
        return id;
    }

    private async Task<Loaded> LoadAsync(VideoId id)
    {
        var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();
        return new Loaded(scope, videos, (await videos.GetByIdAsync(id, Cancellation))!);
    }

    private void DeleteOrSubmit(Video video, bool delete)
    {
        if (delete)
        {
            video.Deleting(_clock);
        }
        else
        {
            video.ImportRestarted(_clock);
        }
    }

    // The two changes made while a Job runs, which leave the state as it is.
    private void ReportOrRenew(Video video, bool renewal)
    {
        if (renewal)
        {
            video.JobLeaseRenewed(JobKind.Details, _clock);
        }
        else
        {
            video.JobProgressReported(JobKind.Details, new JobProgress(40, "Asking YouTube."));
        }
    }

    private void FetchDetails(Video video)
    {
        video.JobClaimed(JobKind.Details, _clock);
        video.DetailsFetched(Details, Note, _clock);
    }

    private async Task<IReadOnlyList<JobId>> SavedJobIdsAsync(VideoId id) =>
        [.. (await ReadAsync(id)).Jobs.Select(job => job.Id).OrderBy(jobId => jobId.Value)];

    private async Task<Job> ReadJobAsync(VideoId id, JobKind kind) =>
        (await ReadAsync(id)).Jobs.Single(job => job.Kind == kind);

    // Read from the table, as a Job is never loaded without its Video.
    private async Task<long> CountJobsAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(Cancellation);
        await using var command = new NpgsqlCommand("""SELECT COUNT(*) FROM "Jobs" """, connection);
        return (long)(await command.ExecuteScalarAsync(Cancellation))!;
    }

    private async Task<Video> ReadAsync(VideoId id)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IReadRepository<Video>>();
        return (await videos.GetByIdAsync(id, Cancellation))!;
    }

    private sealed class AllVideos : Specification<Video>;

    /// <summary>A Video loaded for changing by one of two who may save it, with a repository of its own.</summary>
    private sealed record Loaded(AsyncServiceScope Scope, IRepository<Video> Videos, Video Video) : IAsyncDisposable
    {
        public Task SaveAsync() => Videos.UpdateAsync(Video, Cancellation);

        public ValueTask DisposeAsync() => Scope.DisposeAsync();
    }
}
