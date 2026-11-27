namespace Videomatic.Tests.Support;

/// <summary>Waits for background work, which finishes when it finishes.</summary>
public static class Wait
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan Between = TimeSpan.FromMilliseconds(20);

    public static Task Until(Func<bool> condition, string awaited) =>
        Until(() => Task.FromResult(condition()), awaited);

    public static async Task Until(Func<Task<bool>> condition, string awaited)
    {
        var started = TimeProvider.System.GetTimestamp();
        while (!await condition())
        {
            Assert.True(TimeProvider.System.GetElapsedTime(started) < Limit, $"Gave up waiting for {awaited}.");
            await Task.Delay(Between, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Long enough for background work to have done something, had it been going to.</summary>
    public static Task AWhile() => Task.Delay(TimeSpan.FromMilliseconds(500), TestContext.Current.CancellationToken);
}
