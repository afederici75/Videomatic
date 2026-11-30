using Ardalis.Result;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel.Behaviors.Logging;

namespace Videomatic.Tests.SharedKernel.Behaviors;

public sealed class TypedIdsFixture
{
    [Fact]
    public async Task A_commands_typed_ids_are_logged_from_the_start_and_nothing_else_of_it_is()
    {
        var logs = new RecordedLogs();
        using var factory = LoggerFactory.Create(logging => logging
            .SetMinimumLevel(LogLevel.Trace)
            .AddProvider(logs));
        var behavior = new LoggingBehavior<RenameVideoCommand, Result>(
            new NobodyInParticular(),
            TimeProvider.System,
            factory.CreateLogger<LoggingBehavior<RenameVideoCommand, Result>>());

        await behavior.Handle(
            new RenameVideoCommand(new VideoId(7), "private"),
            _ => Task.FromResult(Result.Success()),
            TestContext.Current.CancellationToken);

        Assert.All(logs.Entries, entry =>
        {
            Assert.Contains(new KeyValuePair<string, object?>("VideoId", 7), entry.Values);
            Assert.DoesNotContain("private", entry.Text);
        });
    }
}
