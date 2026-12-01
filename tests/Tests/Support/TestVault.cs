namespace Videomatic.Tests.Support;

/// <summary>A real Obsidian vault in a temporary folder, as the app finds one on disk.</summary>
public sealed class TestVault : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public TestVault() => Directory.CreateDirectory(At(".obsidian"));

    /// <summary>The Vault's root.</summary>
    public string Path => _folder.Path;

    /// <summary>The full path of something in the Vault, given from its root.</summary>
    public string At(string relative) => System.IO.Path.Combine(Path, relative);

    /// <summary>What a note, given from the Vault's root, says once it is there.</summary>
    public async Task<string> WaitForNoteAsync(string relative)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(10));
        while (!File.Exists(At(relative)))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), limit.Token);
        }

        return await File.ReadAllTextAsync(At(relative), limit.Token);
    }

    /// <summary>Leaves a folder, given from the Vault's root, with only these rights until disposed.</summary>
    public IDisposable LimitRights(string relative, UnixFileMode rights) => new Rights(At(relative), rights);

    public void Dispose() => _folder.Dispose();
}
