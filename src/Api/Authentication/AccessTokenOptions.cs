namespace Videomatic.Api.Authentication;

/// <summary>The one secret that lets the command line or an Obsidian device use the app.</summary>
public sealed class AccessTokenOptions
{
    /// <summary>The part of the settings this comes from, which the command line reads as well.</summary>
    public const string SectionName = "Videomatic";

    /// <summary>The setting for <see cref="Token"/>, as the person finds it.</summary>
    public const string TokenKey = $"{SectionName}:{nameof(Token)}";

    /// <summary>Not kept in <c>appsettings.json</c>: it comes from user secrets or the environment.</summary>
    public string Token { get; init; } = string.Empty;
}
