namespace Videomatic.Tests.Infrastructure.Vault;

/// <summary>What the app asks of the Vault before it will start.</summary>
public sealed class VaultSettingsFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    [Theory]
    [InlineData("", "Videomatic", "No Vault is configured. Set Vault:Path")]
    [InlineData("Documents/Vault", "Videomatic", "Vault:Path must be a full path")]
    [InlineData("/nowhere/at/all", "Videomatic", "cannot be reached: there is no folder there.")]
    [InlineData(null, "Notes/Videomatic", "Vault:Folder must be the name of one folder")]
    [InlineData(null, ".obsidian", "Vault:Folder must be the name of one folder")]
    [InlineData(null, "..", "Vault:Folder must be the name of one folder")]
    public async Task The_app_refuses_to_start_without_a_usable_vault(string? path, string folder, string why)
    {
        await StopApp();

        var failure = Assert.ThrowsAny<Exception>(
            () => RunningApp.Start(Settings with { VaultPath = path ?? Vault.Path, VaultFolder = folder }));

        Assert.Contains(why, failure.Message);
    }

    [Theory]
    [InlineData("videomatic", null)]
    [InlineData("Videomatic", "videos")]
    public async Task The_app_refuses_to_start_when_a_folder_differs_from_its_own_only_in_capitals(
        string folder, string? notes)
    {
        await StopApp();
        Directory.Delete(Vault.At("Videomatic"), recursive: true);
        Directory.CreateDirectory(Vault.At(notes is null ? folder : $"{folder}/{notes}"));

        var failure = Assert.ThrowsAny<Exception>(() => RunningApp.Start(Settings));

        Assert.Contains("only in capitals", failure.Message);
    }

    [Fact]
    public async Task A_missing_folder_is_created_at_the_start_under_the_name_set()
    {
        await StopApp();

        await using var app = RunningApp.Start(Settings with { VaultFolder = "My videos" });

        await Wait.Until(() => Directory.Exists(Vault.At("My videos/Videos")), "the folder to be created");
        Assert.Empty(Directory.EnumerateFileSystemEntries(Vault.At(".obsidian")));
    }
}
