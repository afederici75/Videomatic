namespace Videomatic.SharedKernel;

/// <summary>A rule of the domain was about to be broken, which is a mistake in the calling code.</summary>
public sealed class DomainException(string message) : Exception(message);
