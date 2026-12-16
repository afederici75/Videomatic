using System.Text.Json;

namespace Videomatic.Tests.Infrastructure.Configuration;

public sealed class SettingsFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private string SettingsFile => Path.Combine(ConfigPath, "appsettings.json");

    [Fact]
    public async Task The_first_start_writes_a_settings_file_with_the_defaults()
    {
        using var settings = JsonDocument.Parse(await File.ReadAllTextAsync(SettingsFile, Cancellation));

        Assert.Equal("http://0.0.0.0:5080", settings.RootElement.GetProperty("Urls").GetString());
        Assert.True(settings.RootElement.GetProperty("ConnectionStrings").TryGetProperty("videomatic", out _));
        var vault = settings.RootElement.GetProperty("Vault");
        // Empty, as the app cannot guess where the Vault is.
        Assert.Equal(
            ("", "Videomatic"),
            (vault.GetProperty("Path").GetString(), vault.GetProperty("Folder").GetString()));
    }

    [Fact]
    public async Task A_later_start_keeps_the_persons_settings()
    {
        const string Edited = """{ "Urls": "http://0.0.0.0:6000" }""";
        await File.WriteAllTextAsync(SettingsFile, Edited, Cancellation);

        await RestartAppAsync();

        Assert.Equal(Edited, await File.ReadAllTextAsync(SettingsFile, Cancellation));
    }
}
