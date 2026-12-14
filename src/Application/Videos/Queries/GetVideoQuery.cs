namespace Videomatic.Application.Videos.Queries;

/// <summary>One Video, by its ID. An ID no Video has is not found.</summary>
public sealed record GetVideoQuery(int Id) : IQuery<Result<GetVideoQuery.Response>>
{
    /// <summary>The Video that was asked for.</summary>
    /// <param name="Id">The Video's ID.</param>
    /// <param name="Provider">The site it comes from.</param>
    /// <param name="ProviderVideoId">The Provider's ID for it.</param>
    /// <param name="Address">Where it can be watched.</param>
    /// <param name="Title">What its note says; null while it has no readable note.</param>
    /// <param name="State">Where it stands.</param>
    /// <param name="Reason">Why it failed or waits.</param>
    /// <param name="Jobs">The work on it, in the order it is done.</param>
    public sealed record Response(
        int Id, string Provider, string ProviderVideoId, string Address, string? Title, string State,
        string? Reason, IReadOnlyList<JobItem> Jobs)
    {
        internal static Response From(Video video, string? title) => new(
            video.Id.Value,
            video.ProviderVideoId.ProviderName,
            video.ProviderVideoId.Value,
            video.ProviderVideoId.ToAddress(),
            title,
            video.State.ToString(),
            video.FailureOrWaitingReason(),
            [.. video.Jobs.OrderBy(job => job.Kind).Select(JobItem.From)]);
    }

    /// <summary>One piece of work on the Video, and how it is going.</summary>
    /// <param name="Kind">Which work it is.</param>
    /// <param name="State">Where it stands.</param>
    /// <param name="Percent">How far the latest attempt got.</param>
    /// <param name="Message">What it is doing, or why it waits.</param>
    /// <param name="Attempts">How many attempts have been used.</param>
    /// <param name="Duration">How long the latest finished attempt took.</param>
    /// <param name="Error">Why the last attempt failed.</param>
    public sealed record JobItem(
        string Kind, string State, int Percent, string Message, int Attempts, TimeSpan? Duration, string? Error)
    {
        internal static JobItem From(Job job) => new(
            job.Kind.ToString(),
            job.State.ToString(),
            job.Progress.Percent,
            job.Progress.Message,
            job.Attempts,
            job.Duration,
            job.LastError);
    }

    internal sealed class Handler(IReadRepository<Video> videos, IVault vault)
        : IQueryHandler<GetVideoQuery, Result<Response>>
    {
        private readonly IReadRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));

        private readonly IVault _vault = vault ?? throw new ArgumentNullException(nameof(vault));

        public async Task<Result<Response>> Handle(GetVideoQuery query, CancellationToken cancellationToken)
        {
            var video = await _videos.GetByIdAsync(new VideoId(query.Id), cancellationToken);
            if (video is null)
            {
                return Result.NotFound(VideoMessages.NotFound);
            }

            var titles = await _vault.ReadTitlesAsync([video], cancellationToken);
            return Result.Success(Response.From(video, titles.GetValueOrDefault(video.Id)));
        }
    }
}
