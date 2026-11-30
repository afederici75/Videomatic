using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Videomatic.SharedKernel.Events;

/// <summary>
/// Removes the events published more than 7 days ago, when the app starts and every hour after. An event
/// that was given up stays.
/// </summary>
internal sealed class PublishedDomainEventRemovalService(
    IServiceScopeFactory scopes,
    TimeProvider timeProvider,
    ILogger<PublishedDomainEventRemovalService> logger)
    : BackgroundService
{
    private readonly IServiceScopeFactory _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly ILogger<PublishedDomainEventRemovalService> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, _timeProvider);
        do
        {
            try
            {
                await RemoveAsync(stoppingToken);
            }
            catch (Exception exception) when (!exception.IsStoppingFor(stoppingToken))
            {
                _logger.LogRemovalFailed(exception);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private const int DaysKept = 7;

    // Picked, not measured.
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private async Task RemoveAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var removed = await scope.ServiceProvider.GetRequiredService<IDomainEventRemover>()
            .RemoveAsync(_timeProvider.GetUtcNow() - TimeSpan.FromDays(DaysKept), cancellationToken);
        if (removed > 0)
        {
            _logger.LogRemoved(DaysKept, removed);
        }
    }
}
