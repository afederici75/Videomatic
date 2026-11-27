using Videomatic.Application.Jobs;
using Videomatic.Application.Jobs.Specifications;
using Videomatic.Application.Videos.Specifications;

namespace Videomatic.Application.Videos.Commands;

/// <summary>
/// Imports again what went with the Vault folder: every Video whose note is nowhere in the Vault, and
/// every Failed one. Sent while the folder is still missing, so that after a crash it is simply sent
/// again.
/// </summary>
public sealed record ResubmitForRemovedVaultFolderCommand : ICommand<Result>
{
    internal sealed class Handler(
        IRepository<Video> videos, IRepository<Job> jobs, IVault vault, TimeProvider timeProvider)
        : ICommandHandler<ResubmitForRemovedVaultFolderCommand, Result>
    {
        private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
        private readonly IRepository<Job> _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        private readonly IVault _vault = vault ?? throw new ArgumentNullException(nameof(vault));
        private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

        public async Task<Result> Handle(
            ResubmitForRemovedVaultFolderCommand command, CancellationToken cancellationToken)
        {
            var notes = await _vault.FindNotes(cancellationToken);
            if (!notes.IsSuccessful())
            {
                return notes.ToRefusal();
            }

            // An Import whose Job gave up is on its way to Failed, and counts as Failed here.
            var givenUp = (await _jobs.ListAsync(new GivenUpJobsSpecification(), cancellationToken))
                .Select(job => job.VideoId)
                .ToHashSet();
            var candidates = await _videos.ListAsync(
                new VideosWithSomethingToLoseSpecification(givenUp), cancellationToken);
            var lost = candidates
                .Where(video => video.State == VideoState.Failed
                    || givenUp.Contains(video.Id)
                    || !notes.Value.Contains(video.ProviderVideoId))
                .ToList();
            foreach (var video in lost)
            {
                video.SubmitForLostNote();
            }

            await _videos.UpdateRangeAsync(lost, cancellationToken);
            await _jobs.RestartGivenUp(
                [.. lost.Select(video => video.Id)], _timeProvider.GetUtcNow().UtcDateTime, cancellationToken);
            return Result.Success();
        }
    }
}
