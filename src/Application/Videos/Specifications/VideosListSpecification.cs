namespace Videomatic.Application.Videos.Specifications;

/// <summary>Every Video, oldest first.</summary>
internal sealed class VideosListSpecification : Specification<Video>
{
    public VideosListSpecification() => Query.OrderBy(video => video.Id);
}
