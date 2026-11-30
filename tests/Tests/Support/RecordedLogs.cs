using System.Collections.Concurrent;

namespace Videomatic.Tests.Support;

/// <summary>Keeps what the app logs, including structured values, scopes and errors.</summary>
public sealed class RecordedLogs : ILoggerProvider, ISupportExternalScope
{
    private readonly ConcurrentQueue<RecordedLog> _entries = new();
    private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();

    public IReadOnlyCollection<RecordedLog> Entries => _entries;

    /// <summary>Waits until what has been logged is as asked.</summary>
    public async Task WaitForAsync(Func<IReadOnlyCollection<RecordedLog>, bool> condition)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(5));
        while (!condition(Entries))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), limit.Token);
        }
    }

    public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _scopes = scopeProvider;

    public void Dispose()
    {
    }

    private sealed class Logger(RecordedLogs logs, string category) : ILogger
    {
        private readonly RecordedLogs _logs = logs ?? throw new ArgumentNullException(nameof(logs));
        private readonly string _category = category ?? throw new ArgumentNullException(nameof(category));

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => _logs._scopes.Push(state);

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var values = new List<KeyValuePair<string, object?>>();
            _logs._scopes.ForEachScope((scope, found) => Add(found, scope), values);
            Add(values, state);
            _logs._entries.Enqueue(new RecordedLog(
                _category, logLevel, formatter(state, exception), exception?.ToString(), values));
        }

        private static void Add(List<KeyValuePair<string, object?>> values, object? source)
        {
            if (source is IEnumerable<KeyValuePair<string, object?>> pairs)
            {
                values.AddRange(pairs);
            }
        }
    }
}
