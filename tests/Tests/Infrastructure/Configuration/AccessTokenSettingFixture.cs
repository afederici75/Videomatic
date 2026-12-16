namespace Videomatic.Tests.Infrastructure.Configuration;

public sealed class AccessTokenSettingFixture(PostgresContainer postgres)
{
    private readonly PostgresContainer _postgres = postgres ?? throw new ArgumentNullException(nameof(postgres));

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void The_app_refuses_to_start_without_an_access_token(string token)
    {
        using var vault = new TestVault();

        var failure = Assert.ThrowsAny<Exception>(() => RunningApp.Start(
            _postgres.NewDatabaseConnectionString(), token, vault.Path, new RecordedLogs(), new RecordedTraces()));

        Assert.Contains("No Access token is set. Set Videomatic:Token", failure.Message);
    }
}
