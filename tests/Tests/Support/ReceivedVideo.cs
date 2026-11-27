namespace Videomatic.Tests.Support;

/// <summary>A Video as the API sends it, spelled out here so a change to the contract fails a test.</summary>
public sealed record ReceivedVideo(int Id, string Provider, string ProviderVideoId, string Address, string State);
