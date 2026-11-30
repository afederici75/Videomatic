using System.Text.Json.Serialization;

namespace Videomatic.Application.Videos.Commands;

/// <summary>
/// The person's submission of a video, by its YouTube ID or any address of it. A Video already in the
/// library is refused with a <see cref="DuplicateException"/>.
/// </summary>
public sealed record SubmitVideoCommand(string Address) : ICommand<Result<SubmitVideoResponse>>
{
    /// <summary>The video the address names, for logs and spans. Null if it names none.</summary>
    [JsonIgnore]
    public ProviderVideoId? ProviderVideoId =>
        Domain.Videos.ValueObjects.ProviderVideoId.TryParse(Address, out var named) ? named : null;

    internal sealed class Validator : AbstractValidator<SubmitVideoCommand>
    {
        public Validator() => RuleFor(command => command.Address).NamesAVideo();
    }

    internal sealed class Handler(IRepository<Video> videos, TimeProvider timeProvider)
        : ICommandHandler<SubmitVideoCommand, Result<SubmitVideoResponse>>
    {
        private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
        private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

        public async Task<Result<SubmitVideoResponse>> Handle(
            SubmitVideoCommand command, CancellationToken cancellationToken)
        {
            var providerVideoId = ProviderVideoId.Parse(command.Address);
            var video = Video.Create(providerVideoId, _timeProvider);
            // Saves at once, which is when the database gives the Video its ID.
            await _videos.AddAsync(video, cancellationToken);
            return Result.Created(SubmitVideoResponse.From(video));
        }
    }
}
