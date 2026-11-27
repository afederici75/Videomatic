using Microsoft.Extensions.Hosting;
using Videomatic.Application;

namespace Videomatic.Infrastructure.Persistence;

/// <summary>Brings the database up to date before the app answers its first request.</summary>
internal sealed class DatabaseMigrator(IServiceScopeFactory scopes)
    : IHostedLifecycleService
{
    private const string OperationName = "MigrateDatabase";

    private readonly IServiceScopeFactory _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));

    public async Task StartingAsync(CancellationToken cancellationToken)
    {
        // One span, so that its many database commands make one trace.
        using var span = ApplicationTelemetry.Traces.StartActivity(OperationName);
        await using var scope = _scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<VideomaticDbContext>();
        try
        {
            await database.Database.MigrateAsync(cancellationToken);
        }
        catch (Exception exception) when (!exception.IsStoppingFor(cancellationToken))
        {
            // The host logs it; the span has to be told.
            span.MarkFailed(exception);
            throw;
        }
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
