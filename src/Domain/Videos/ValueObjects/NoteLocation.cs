namespace Videomatic.Domain.Videos.ValueObjects;

/// <summary>Where a Video note is: its path from the Vault's root, with forward slashes.</summary>
public sealed record NoteLocation
{
    private const char Separator = '/';
    private const char OtherSeparator = '\\';
    private const string ParentFolder = "..";

    public NoteLocation(string value)
    {
        var path = value?.Trim() ?? string.Empty;
        if (path.Length == 0)
        {
            throw new DomainException("A note location needs a path.");
        }

        if (path.StartsWith(Separator)
            || path.Contains(OtherSeparator)
            || path.Split(Separator).Contains(ParentFolder))
        {
            throw new DomainException("A note location is a path inside the Vault, with forward slashes.");
        }

        Value = path;
    }

    public string Value { get; }
}
