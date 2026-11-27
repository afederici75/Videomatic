namespace Videomatic.Application.Videos;

/// <summary>Rules that more than one validator applies.</summary>
internal static class VideoRuleExtensions
{
    public static IRuleBuilderOptions<T, string?> NamesAVideo<T>(this IRuleBuilder<T, string?> rule) => rule
        .Must(text => ProviderVideoId.TryParse(text, out _))
        .WithMessage(VideoMessages.NotAVideo);
}
