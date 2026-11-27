namespace Videomatic.Domain.Videos.ValueObjects;

/// <summary>
/// What makes two submitted addresses the same Video: the Provider and the Provider's own ID.
/// It is never the key, which the database assigns.
/// </summary>
public sealed record ProviderVideoId(Provider Provider, string Value)
{
    private const char Separator = ':';

    public string ProviderName => Provider.ToString().ToLowerInvariant();

    public override string ToString() => $"{ProviderName}{Separator}{Value}";
}
