namespace Videomatic.Application;

/// <summary>
/// The name the app's spans are published under, and the tags that say which Video and Job a span is about,
/// so that the dashboard can find every span of one.
/// </summary>
public static class ApplicationTelemetry
{
    public const string Name = "Videomatic";

    public static ActivitySource Traces { get; } = new(Name);

    /// <summary>Tags a span with the video it is about, before it is a Video.</summary>
    public static void TagVideo(this Activity? span, ProviderVideoId providerVideoId)
    {
        span?.SetTag(VideoProviderTag, providerVideoId.ProviderName);
        span?.SetTag(VideoProviderIdTag, providerVideoId.Value);
    }

    /// <summary>Tags a span with the Video it is about.</summary>
    public static void TagVideo(this Activity? span, VideoId videoId, ProviderVideoId providerVideoId)
    {
        span?.SetTag(VideoIdTag, videoId.Value);
        span.TagVideo(providerVideoId);
    }

    /// <summary>Tags a span with the Video it is about.</summary>
    public static void TagVideo(this Activity? span, Video video) => span.TagVideo(video.Id, video.ProviderVideoId);

    /// <summary>Tags a span with the Job it is about, as an event names it.</summary>
    public static void TagJob(this Activity? span, JobId jobId) => span?.SetTag(JobIdTag, jobId.Value);

    /// <summary>Tags a span with the Job it is about, and which attempt at it.</summary>
    public static void TagJob(this Activity? span, Job job)
    {
        span.TagJob(job.Id);
        span?.SetTag(JobKindTag, job.Kind.ToString());
        span?.SetTag(JobAttemptTag, job.Attempts);
    }

    private const string VideoIdTag = "videomatic.video.id";
    private const string VideoProviderTag = "videomatic.video.provider";
    private const string VideoProviderIdTag = "videomatic.video.provider_id";
    private const string JobIdTag = "videomatic.job.id";
    private const string JobKindTag = "videomatic.job.kind";
    private const string JobAttemptTag = "videomatic.job.attempt";
}
