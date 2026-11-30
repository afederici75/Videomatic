namespace Videomatic.Tests.Infrastructure.Vault;

/// <summary>What the app asks of the Vault before it will start.</summary>
public sealed class VaultSettingsFixture(PostgresContainer postgres) : IDisposable
{
    private readonly PostgresContainer _postgres = postgres ?? throw new ArgumentNullException(nameof(postgres));
    private readonly TemporaryFolder _config = new();
    private readonly TestVault _vault = new();

    [Fact]
    public void The_app_refuses_to_start_without_a_vault_path() =>
        Assert.Contains("No Vault is configured. Set Vault:Path", Refusal(string.Empty));

    [Fact]
    public void The_app_refuses_to_start_with_a_path_that_is_not_full() =>
        Assert.Contains("Vault:Path must be a full path, and Documents/Vault is not", Refusal("Documents/Vault"));

    [Fact]
    public void The_app_refuses_to_start_when_there_is_no_folder_at_the_path()
    {
        var nowhere = _vault.At("nowhere");

        Assert.Contains($"{nowhere} is not an Obsidian vault", Refusal(nowhere));
    }

    [Fact]
    public void The_app_refuses_to_start_when_the_folder_at_the_path_is_not_an_obsidian_vault()
    {
        Directory.Delete(_vault.At(".obsidian"));

        Assert.Contains($"{_vault.Path} is not an Obsidian vault", Refusal(_vault.Path));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Notes/Videomatic")]
    [InlineData("Notes\\Videomatic")]
    [InlineData(".obsidian")]
    [InlineData("..")]
    public void The_app_refuses_to_start_when_the_folder_is_not_one_name(string folder) =>
        Assert.Contains("Vault:Folder must be the name of one folder", Refusal(_vault.Path, folder));

    [Theory]
    [InlineData("videomatic", "videomatic", "Videomatic")]
    [InlineData("Videomatic/videos", "videos", "Videos")]
    public void The_app_refuses_to_start_when_a_folder_differs_from_its_own_only_in_capitals(
        string there, string found, string own)
    {
        Directory.CreateDirectory(_vault.At(there));

        Assert.Contains($"The folder {found} in the Vault differs from {own} only in capitals", Refusal(_vault.Path));
    }

    [Theory]
    [InlineData(UnixFileMode.UserWrite | UnixFileMode.UserExecute)]
    [InlineData(UnixFileMode.None)]
    public void The_app_refuses_to_start_when_the_vault_cannot_be_read(UnixFileMode rights)
    {
        using var unreadable = _vault.LimitRights(string.Empty, rights);

        Assert.Contains($"The Vault at {_vault.Path} cannot be read", Refusal(_vault.Path));
    }

    [Fact]
    public async Task A_missing_folder_is_created_at_the_start()
    {
        await using var app = Start(_vault.Path);

        Assert.True(Directory.Exists(_vault.At("Videomatic/Videos")));
        Assert.Empty(Directory.EnumerateFileSystemEntries(_vault.At(".obsidian")));
    }

    [Fact]
    public async Task The_folder_is_created_under_the_name_set()
    {
        await using var app = Start(_vault.Path, "My videos");

        Assert.True(Directory.Exists(_vault.At("My videos/Videos")));
    }

    [Fact]
    public async Task A_later_start_leaves_the_folders_as_they_were()
    {
        Directory.CreateDirectory(_vault.At("Videomatic/Videos"));
        await File.WriteAllTextAsync(
            _vault.At("Videomatic/Videos/Mine.md"), "Mine", TestContext.Current.CancellationToken);

        await using var app = Start(_vault.Path);

        var left = Assert.Single(Directory.EnumerateFileSystemEntries(_vault.At("Videomatic/Videos")));
        Assert.Equal(_vault.At("Videomatic/Videos/Mine.md"), left);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Videomatic/Videos")]
    public void The_app_refuses_to_start_when_it_cannot_write_in_the_vault(string readOnly)
    {
        Directory.CreateDirectory(_vault.At(readOnly));
        using var rights = _vault.LimitRights(readOnly, UnixFileMode.UserRead | UnixFileMode.UserExecute);

        Assert.Contains($"The Vault at {_vault.Path} cannot be written", Refusal(_vault.Path));
    }

    public void Dispose()
    {
        _config.Dispose();
        _vault.Dispose();
    }

    private string Refusal(string vaultPath, string vaultFolder = "Videomatic") =>
        Assert.ThrowsAny<Exception>(() => Start(vaultPath, vaultFolder)).Message;

    private RunningApp Start(string vaultPath, string vaultFolder = "Videomatic") => RunningApp.Start(
        _postgres.NewDatabaseConnectionString(),
        _config,
        vaultPath,
        new RecordedLogs(),
        new RecordedTraces(),
        vaultFolder: vaultFolder);
}
