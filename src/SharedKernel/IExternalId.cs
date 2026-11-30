namespace Videomatic.SharedKernel;

/// <summary>The ID another system knows something by, which logs and spans name beside the app's own.</summary>
public interface IExternalId
{
    /// <summary>The system that gave the ID, which is what logs and spans call it.</summary>
    string Issuer { get; }

    string Value { get; }
}
