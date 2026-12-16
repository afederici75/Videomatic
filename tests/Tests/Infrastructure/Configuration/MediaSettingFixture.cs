namespace Videomatic.Tests.Infrastructure.Configuration;

public sealed class MediaSettingFixture(PostgresContainer postgres)
{
    private readonly PostgresContainer _postgres = postgres ?? throw new ArgumentNullException(nameof(postgres));

    [Fact]
    public async Task The_worker_refuses_to_start_without_a_folder_for_audio()
    {
        Assert.Contains("No folder for audio is configured. Set Media:AudioPath", await RefusalAsync(string.Empty));
    }

    [Fact]
    public async Task The_worker_refuses_to_start_with_a_folder_that_is_not_full()
    {
        Assert.Contains("Media:AudioPath must be a full path", await RefusalAsync("audio"));
    }

    [Fact]
    public async Task The_worker_refuses_to_start_with_a_folder_that_is_not_there()
    {
        using var folder = new TemporaryFolder();
        var missing = Path.Combine(folder.Path, "audio");

        Assert.Contains($"The folder for audio, {missing}, does not exist.", await RefusalAsync(missing));
    }

    private async Task<string> RefusalAsync(string audioPath)
    {
        using var vault = new TestVault();
        var failure = await Assert.ThrowsAnyAsync<Exception>(() => RunningWorker.StartAsync(
            _postgres.NewDatabaseConnectionString(), vault.Path, audioPath, new RecordedLogs(), new RecordedTraces()));
        return failure.Message;
    }
}
