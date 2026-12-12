using Microsoft.Extensions.DependencyInjection;
using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.Events;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel.Events;

namespace Videomatic.Tests.SharedKernel.EntityFrameworkCore;

/// <summary>
/// The saved events are a queue that readers share. The app's own publisher is off, so that the tests are the
/// readers.
/// </summary>
public sealed class DatabaseDomainEventQueueFixture(PostgresContainer postgres) : OutboxTest(postgres)
{
    protected override bool RunsWorker => false;

    [Fact]
    public async Task A_row_saved_by_another_program_is_read_as_soon_as_it_is_announced()
    {
        await using var reading = await ReadingAsync();

        await InsertAsync("A", dueIn: TimeSpan.Zero, announce: true);

        Assert.Equal(["A"], await reading.NextAsync(1, within: TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public async Task A_row_saved_while_no_one_was_reading_is_read_when_reading_starts()
    {
        await InsertAsync("A", dueIn: TimeSpan.Zero, announce: true);

        await using var reading = await ReadingAsync();

        Assert.Equal(["A"], await reading.NextAsync(1, within: TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public async Task A_row_is_read_once_it_comes_due_and_not_before()
    {
        await InsertAsync("A", dueIn: TimeSpan.FromSeconds(1.5), announce: true);
        await using var reading = await ReadingAsync();

        await Assert.ThrowsAsync<TimeoutException>(() => reading.NextAsync(1, within: TimeSpan.FromSeconds(1)));
        Assert.Equal(["A"], await reading.NextAsync(1, within: TimeSpan.FromSeconds(2)));
        // The wait that ended at the due time has not broken the connection that listens.
        await InsertAsync("B", dueIn: TimeSpan.Zero, announce: true);
        Assert.Equal(["B"], await reading.NextAsync(1, within: TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public async Task A_row_another_reader_holds_is_not_read_until_its_hold_runs_out()
    {
        await InsertAsync("Held", dueIn: TimeSpan.Zero, heldFor: TimeSpan.FromSeconds(1.5));
        await InsertAsync("Dead", dueIn: TimeSpan.Zero, heldFor: TimeSpan.FromSeconds(-1));
        await using var reading = await ReadingAsync();

        Assert.Equal(["Dead"], await reading.NextAsync(1, within: TimeSpan.FromSeconds(2)));
        await Assert.ThrowsAsync<TimeoutException>(() => reading.NextAsync(1, within: TimeSpan.FromSeconds(0.5)));
        Assert.Equal(["Held"], await reading.NextAsync(1, within: TimeSpan.FromSeconds(3)));
    }

    [Fact]
    public async Task Readers_that_share_rows_never_read_one_twice_nor_miss_one()
    {
        const int rows = 120;
        foreach (var number in Enumerable.Range(1, rows))
        {
            await InsertAsync($"E{number}", dueIn: TimeSpan.Zero);
        }

        var readers = new List<Reading>();
        for (var reader = 0; reader < 6; reader++)
        {
            readers.Add(await ReadingAsync());
        }

        var read = (await Task.WhenAll(readers.Select(reader => reader.DrainAsync(rows, TimeSpan.FromSeconds(10)))))
            .SelectMany(names => names).ToList();
        foreach (var reader in readers)
        {
            await reader.DisposeAsync();
        }

        Assert.Equal(rows, read.Count);
        Assert.Equal(rows, read.Distinct().Count());
    }

    [Fact]
    public async Task A_row_saved_in_a_transaction_is_read_only_once_it_is_committed()
    {
        await using var reading = await ReadingAsync();
        await using var connection = new Npgsql.NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(Cancellation);
        await using var transaction = await connection.BeginTransactionAsync(Cancellation);
        await InsertAsync("A", dueIn: TimeSpan.Zero, announce: true, connection, transaction);

        await Assert.ThrowsAsync<TimeoutException>(() => reading.NextAsync(1, within: TimeSpan.FromSeconds(0.5)));
        await transaction.CommitAsync(Cancellation);

        Assert.Equal(["A"], await reading.NextAsync(1, within: TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public async Task A_saved_event_announces_itself_to_readers()
    {
        await using var reading = await ReadingAsync();

        await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), new StoppedClock()));

        Assert.Equal(["VideoImportStartedEvent"], await reading.NextAsync(1, within: TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public async Task A_lane_reads_only_its_own_event_types_and_the_quick_lane_all_the_others()
    {
        await InsertAsync(nameof(VideoImportStartedEvent), dueIn: TimeSpan.Zero);
        await InsertAsync(nameof(VideoDeletingEvent), dueIn: TimeSpan.Zero);
        await InsertAsync(nameof(VideoDetailsFetchedEvent), dueIn: TimeSpan.Zero);
        var network = EventLane.Slow("Network", typeof(VideoImportStartedEvent), typeof(VideoDetailsFetchedEvent));
        await using var networkReading = await ReadingAsync(network);
        await using var quickReading = await ReadingAsync(EventLane.Quick("Quick", network));

        Assert.Equal(
            [nameof(VideoImportStartedEvent), nameof(VideoDetailsFetchedEvent)],
            await networkReading.NextAsync(2, within: TimeSpan.FromSeconds(2)));
        Assert.Equal([nameof(VideoDeletingEvent)], await quickReading.NextAsync(1, within: TimeSpan.FromSeconds(2)));
        await Assert.ThrowsAsync<TimeoutException>(
            () => networkReading.NextAsync(1, within: TimeSpan.FromSeconds(0.5)));
        await Assert.ThrowsAsync<TimeoutException>(
            () => quickReading.NextAsync(1, within: TimeSpan.FromSeconds(0.5)));
    }

    [Fact]
    public async Task A_lane_waits_for_its_own_rows_not_for_those_of_others_that_are_due_later()
    {
        // A row of another lane, due far later, must neither wake this lane nor keep it from waiting.
        await InsertAsync(nameof(VideoDeletingEvent), dueIn: TimeSpan.FromMilliseconds(100));
        var network = EventLane.Slow("Network", typeof(VideoImportStartedEvent));
        await using var reading = await ReadingAsync(network);

        await Assert.ThrowsAsync<TimeoutException>(() => reading.NextAsync(1, within: TimeSpan.FromSeconds(0.5)));
        await InsertAsync(nameof(VideoImportStartedEvent), dueIn: TimeSpan.Zero, announce: true);

        Assert.Equal([nameof(VideoImportStartedEvent)], await reading.NextAsync(1, within: TimeSpan.FromSeconds(2)));
    }

    private async Task<Reading> ReadingAsync(EventLane? lane = null)
    {
        var scope = App.Services.CreateAsyncScope();
        var queue = scope.ServiceProvider.GetRequiredService<IDomainEventQueue>();
        return new Reading(scope, queue, lane ?? EventLane.Quick("All"), Cancellation);
    }

    // Straight into the table, as another program would.
    private async Task InsertAsync(
        string type, TimeSpan dueIn, bool announce = false, Npgsql.NpgsqlConnection? connection = null,
        Npgsql.NpgsqlTransaction? transaction = null, TimeSpan? heldFor = null)
    {
        var own = connection is null;
        connection ??= new Npgsql.NpgsqlConnection(ConnectionString);
        if (own)
        {
            await connection.OpenAsync(Cancellation);
        }

        await using var command = new Npgsql.NpgsqlCommand(
            """
            INSERT INTO "OutboxMessages" ("Type", "Data", "Status", "AttemptCount", "DueOn", "ClaimedUntil", "CreatedBy", "CreatedOn")
            VALUES (@type, '{}', 'Waiting', 0, now() + @due, now() + @held, 'owner', now());
            SELECT CASE WHEN @announce THEN pg_notify('outbox_saved', '') END
            """,
            connection, transaction);
        command.Parameters.AddWithValue("type", type);
        command.Parameters.AddWithValue("due", dueIn);
        command.Parameters.Add(new Npgsql.NpgsqlParameter("held", NpgsqlTypes.NpgsqlDbType.Interval)
        {
            Value = (object?)heldFor ?? DBNull.Value,
        });
        command.Parameters.AddWithValue("announce", announce);
        await command.ExecuteNonQueryAsync(Cancellation);
        if (own)
        {
            await connection.DisposeAsync();
        }
    }

    /// <summary>One reader, which reads in the background and hands over what it has read.</summary>
    private sealed class Reading : IAsyncDisposable
    {
        private readonly AsyncServiceScope _scope;
            private readonly CancellationTokenSource _stop;
        private readonly System.Threading.Channels.Channel<OutboxMessage> _read =
            System.Threading.Channels.Channel.CreateBounded<OutboxMessage>(1);
        private readonly Task _reading;

        public Reading(
            AsyncServiceScope scope, IDomainEventQueue queue, EventLane lane, CancellationToken cancellationToken)
        {
            _scope = scope;
            _stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _reading = Task.Run(async () =>
            {
                try
                {
                    await foreach (var message in queue.ReadAsync(lane, _stop.Token))
                    {
                        await _read.Writer.WriteAsync(message, _stop.Token);
                    }
                }
                catch (OperationCanceledException)
                {
                }
            }, cancellationToken);
        }

        public async Task<OutboxMessage> NextMessageAsync(TimeSpan within)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
            limit.CancelAfter(within);
            try
            {
                return await _read.Reader.ReadAsync(limit.Token);
            }
            catch (OperationCanceledException) when (!_stop.IsCancellationRequested)
            {
                throw new TimeoutException($"Nothing was read within {within}.");
            }
        }

        public async Task<IReadOnlyList<string>> NextAsync(int count, TimeSpan within)
        {
            var types = new List<string>();
            for (var i = 0; i < count; i++)
            {
                types.Add((await NextMessageAsync(within)).Type);
            }

            return types;
        }

        /// <summary>What is read until the given count is reached, or the time is up.</summary>
        public async Task<IReadOnlyList<string>> DrainAsync(int enough, TimeSpan within)
        {
            var types = new List<string>();
            try
            {
                while (types.Count < enough)
                {
                    types.Add((await NextMessageAsync(within)).Type);
                }
            }
            catch (TimeoutException)
            {
            }

            return types;
        }

        public async ValueTask DisposeAsync()
        {
            await _stop.CancelAsync();
            await _reading;
            _stop.Dispose();
            await _scope.DisposeAsync();
        }
    }
}
