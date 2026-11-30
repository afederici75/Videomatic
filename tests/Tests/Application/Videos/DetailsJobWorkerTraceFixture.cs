using Microsoft.Extensions.DependencyInjection;

namespace Videomatic.Tests.Application.Videos;

[Collection(AloneCollection.Name)]
public sealed class DetailsJobWorkerTraceFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private readonly StoppedClock _clock = new();

    protected override bool RunsJobs => true;

    [Fact]
    public async Task Looking_for_a_job_leaves_no_trace()
    {
        Traces.Clear();

        for (var second = 0; second < 5; second++)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(TimeSpan.FromMilliseconds(100), Cancellation);
        }

        Assert.Empty(Traces.Spans);
    }

    protected override void Register(IServiceCollection services) => services.AddSingleton<TimeProvider>(_clock);
}
