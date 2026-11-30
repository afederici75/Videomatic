namespace Videomatic.Tests.Support;

/// <summary>Other rights on a folder for a while. The tests run on Linux, as the app does.</summary>
internal sealed class Rights : IDisposable
{
    private readonly string _folder;
    private readonly UnixFileMode _before;

    public Rights(string folder, UnixFileMode rights)
    {
        if (OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Windows has no such rights.");
        }

        _folder = folder;
        _before = File.GetUnixFileMode(folder);
        File.SetUnixFileMode(folder, rights);
    }

    public void Dispose()
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(_folder, _before);
        }
    }
}
