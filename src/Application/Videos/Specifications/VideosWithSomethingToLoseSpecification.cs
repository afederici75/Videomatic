namespace Videomatic.Application.Videos.Specifications;

/// <summary>
/// The Videos that removing the Vault folder may touch: those with a note, Failed ones, and those about
/// to be Failed.
/// </summary>
internal sealed class VideosWithSomethingToLoseSpecification : Specification<Video>
{
    public VideosWithSomethingToLoseSpecification(IReadOnlyCollection<VideoId> givenUp)
    {
        var ids = givenUp.ToList();
        Query.Where(video => video.State == VideoState.Failed || video.NoteLocation != null || ids.Contains(video.Id))
            .OrderBy(video => video.Id);
    }
}
