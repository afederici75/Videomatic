namespace Videomatic.Domain.Videos.ValueObjects;

/// <summary>Where a Video note was last seen: its path from the Vault's root, with forward slashes.</summary>
public sealed record NoteLocation(string Value)
{
    public override string ToString() => Value;
}
