namespace Videomatic.Application.Jobs.EventHandlers;

/// <summary>
/// Ends an Import whose Job gave up: removes the note it made, and only then marks the Video Failed.
/// While the Vault is out of reach it does neither.
/// </summary>
internal sealed class FailVideoHandler(IReadRepository<Job> jobs, IRepository<Video> videos, IVault vault)
    : IDomainEventHandler<JobGaveUpEvent>
{
    private readonly IReadRepository<Job> _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
    private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
    private readonly IVault _vault = vault ?? throw new ArgumentNullException(nameof(vault));

    public async Task<Result> Handle(JobGaveUpEvent domainEvent, CancellationToken cancellationToken)
    {
        var job = await _jobs.GetByIdAsync(domainEvent.JobId, cancellationToken);
        var video = await _videos.GetByIdAsync(domainEvent.VideoId, cancellationToken);
        // The Job may have started over since, as when the Vault folder was removed.
        if (job is not { State: JobState.Failed, LastError: { } reason }
            || video is not { State: VideoState.Importing })
        {
            return Result.Success();
        }

        if (video.NoteIsFromThisImport)
        {
            var removed = await _vault.RemoveNote(video.ProviderVideoId, video.NoteLocation, cancellationToken);
            if (!removed.IsSuccessful())
            {
                return removed;
            }
        }

        video.Fail(reason);
        await _videos.UpdateAsync(video, cancellationToken);
        return Result.Success();
    }
}
