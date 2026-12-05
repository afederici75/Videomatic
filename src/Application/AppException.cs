namespace Videomatic.Application;

/// <summary>An event handler cannot do its work yet, so the event is published again.</summary>
public sealed class AppException(string message) : Exception(message);
