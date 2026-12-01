namespace Videomatic.Tests.Support;

/// <summary>Waits for what the app does in the background.</summary>
public static class Wait
{
    /// <summary>Waits, for ten seconds at most, until what is asked is so.</summary>
    public static async Task UntilAsync(Func<bool> condition)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(10));
        while (!condition())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), limit.Token);
        }
    }
}
