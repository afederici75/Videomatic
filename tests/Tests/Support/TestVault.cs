namespace Videomatic.Tests.Support;

/// <summary>A real Obsidian vault in a temporary folder, as the app finds one on disk.</summary>
public sealed class TestVault : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public TestVault() => Directory.CreateDirectory(System.IO.Path.Combine(Path, ".obsidian"));

    public string Path => System.IO.Path.Combine(_folder.Path, "Vault");

    /// <summary>The full path of something in the Vault, given from its root.</summary>
    public string At(string relative) => System.IO.Path.Combine(Path, relative);

    public bool Has(string relative) => File.Exists(At(relative));

    /// <summary>Every note in the Vault folder, by its path from the Vault's root.</summary>
    public IReadOnlyList<string> Notes() => Directory.Exists(At("Videomatic"))
        ?
        [
            .. Directory.EnumerateFiles(At("Videomatic"), "*.md", SearchOption.AllDirectories)
                .Select(file => System.IO.Path.GetRelativePath(Path, file))
                .Order(StringComparer.Ordinal),
        ]
        : [];

    public async Task<string> WaitForNote(string relative)
    {
        await Wait.Until(() => Has(relative), $"a note at {relative}; there are: {string.Join(", ", Notes())}");
        return await File.ReadAllTextAsync(At(relative), TestContext.Current.CancellationToken);
    }

    public async Task Write(string relative, string text)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(At(relative))!);
        await File.WriteAllTextAsync(At(relative), text, TestContext.Current.CancellationToken);
    }

    /// <summary>Takes the whole Vault away, as unplugging its drive would.</summary>
    public void Disconnect() => Directory.Move(Path, Away);

    public void Reconnect() => Directory.Move(Away, Path);

    private string Away => Path + " (away)";

    public void Dispose() => _folder.Dispose();
}
