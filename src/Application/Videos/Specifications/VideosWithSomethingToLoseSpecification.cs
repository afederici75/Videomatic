namespace Videomatic.Application.Videos.Specifications;

/// <summary>The Videos that removing the Vault folder may touch: those with a note, and Failed ones.</summary>
internal sealed class VideosWithSomethingToLoseSpecification : Specification<Video>
{
    public VideosWithSomethingToLoseSpecification() =>
        Query.Where(video => video.State == VideoState.Failed || video.NoteLocation != null)
            .OrderBy(video => video.Id);
}
