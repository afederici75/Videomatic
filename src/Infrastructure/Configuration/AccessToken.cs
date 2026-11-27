using System.Security.Cryptography;
using System.Text;

namespace Videomatic.Infrastructure.Configuration;

/// <summary>
/// The one secret that lets the command line or an Obsidian device use this Install.
/// It gives out no text, so that it cannot end up in a log by accident.
/// </summary>
public sealed class AccessToken(string value)
{
    private readonly byte[] _hash = Hash(value);

    // Comparing hashes in fixed time tells a caller nothing about how close a guess was.
    public bool Matches(string candidate) => CryptographicOperations.FixedTimeEquals(_hash, Hash(candidate));

    private static byte[] Hash(string text) => SHA256.HashData(Encoding.UTF8.GetBytes(text));
}
