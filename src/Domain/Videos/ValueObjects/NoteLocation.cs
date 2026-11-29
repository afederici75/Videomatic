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
            throw new DomainException("A note location requires a path, and the one given is null or blank.");
        }

        if (path.StartsWith(Separator)
            || path.Contains(OtherSeparator)
            || path.Split(Separator).Contains(ParentFolder))
        {
            throw new DomainException("A note location cannot start with '/', contain '\\' or contain a '..' folder.");
        }

        Value = path;
    }

    public string Value { get; }
}
