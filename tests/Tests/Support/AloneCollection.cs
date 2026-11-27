namespace Videomatic.Tests.Support;

/// <summary>
/// For tests that watch trace steps, which every app running in the test process shares.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class AloneCollection
{
    public const string Name = "Alone";
}
