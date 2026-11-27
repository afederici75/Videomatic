using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Videomatic.SharedKernel.Telemetry;

namespace Videomatic.Infrastructure.Persistence;

/// <summary>Brings the database up to date before the app answers its first request.</summary>
internal sealed class DatabaseMigrator(IServiceScopeFactory scopes, OperationRecorder recorder)
    : IHostedLifecycleService
{
    private const string OperationName = "MigrateDatabase";

    private readonly IServiceScopeFactory _scopes = scopes;
    private readonly OperationRecorder _recorder = recorder;

    public async Task StartingAsync(CancellationToken cancellationToken) =>
        // Recorded as one operation, so that its many database commands make one trace.
        await _recorder.Record(OperationName, this, Migrate, cancellationToken);

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async ValueTask<Result> Migrate(CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<VideomaticDbContext>();
        await database.Database.MigrateAsync(cancellationToken);
        return Result.Success();
    }
}
