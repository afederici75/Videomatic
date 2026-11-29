namespace Videomatic.Domain.Videos.ValueObjects;

/// <summary>Where a Video note is: its path from the Vault's root, with forward slashes.</summary>
public sealed record NoteLocation
{
    public NoteLocation(string value)
    {
        var path = value?.Trim() ?? string.Empty;
        if (path.Length == 0)
        {
            throw new DomainException("A note location needs a path.");
        }

        Value = path;
    }

    public string Value { get; }
}
