using Videomatic.Application.Videos.Specifications;

namespace Videomatic.Application.Videos.Commands;

/// <summary>
/// Imports again what went with the Vault folder: every Video whose note is nowhere in the Vault, and
/// every Failed one. Sent while the folder is still missing, so that after a crash it is simply sent
/// again.
/// </summary>
public sealed record ResubmitForRemovedVaultFolderCommand : ICommand<Result>
{
    internal sealed class Handler(IRepository<Video> videos, IVault vault)
        : ICommandHandler<ResubmitForRemovedVaultFolderCommand, Result>
    {
        private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
        private readonly IVault _vault = vault ?? throw new ArgumentNullException(nameof(vault));

        public async Task<Result> Handle(
            ResubmitForRemovedVaultFolderCommand command, CancellationToken cancellationToken)
        {
            var notes = await _vault.FindNotes(cancellationToken);
            if (!notes.IsSuccessful())
            {
                return notes.ToRefusal();
            }

            var candidates = await _videos.ListAsync(new VideosWithSomethingToLoseSpecification(), cancellationToken);
            var lost = candidates
                .Where(video => video.State == VideoState.Failed || !notes.Value.Contains(video.ProviderVideoId))
                .ToList();
            foreach (var video in lost)
            {
                video.SubmitForLostNote();
            }

            await _videos.UpdateRangeAsync(lost, cancellationToken);
            return Result.Success();
        }
    }
}
