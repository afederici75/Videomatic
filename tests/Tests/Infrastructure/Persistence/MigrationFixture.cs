using System.Diagnostics;

namespace Videomatic.Tests.Infrastructure.Persistence;

[Collection(AloneCollection.Name)]
public sealed class MigrationFixture
{
    [Fact]
    public void A_database_that_cannot_be_prepared_is_marked_on_the_span()
    {
        using var config = new TemporaryFolder();
        using var vault = new TestVault();
        var traces = new RecordedTraces();

        // Port 1 is reserved, so no database answers there.
        Assert.ThrowsAny<Exception>(() => RunningApp.Start(new RunningAppSettings
        {
            ConnectionString = "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=2",
            ConfigPath = config.Path,
            VaultPath = vault.Path,
            Traces = traces,
        }));

        var span = Assert.Single(traces.Spans, candidate => candidate.OperationName == "MigrateDatabase");
        Assert.Equal(ActivityStatusCode.Error, span.Status);
    }
}
