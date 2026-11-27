namespace Videomatic.Tests.Support;

public sealed class TemporaryFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("videomatic-tests-").FullName;

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
