// PROTOTYPE: throwaway database, safe to wipe.
using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Proto.Application;
using Proto.Domain;

namespace Proto.Host;

/// While on, Npgsql creates no trace spans (queue checks and lease renewals).
public static class Quiet
{
    private static readonly AsyncLocal<bool> Flag = new();
    public static bool IsOn => Flag.Value;
    public static IDisposable On() { var was = Flag.Value; Flag.Value = true; return new Restore(was); }
    private sealed class Restore(bool was) : IDisposable { public void Dispose() => Flag.Value = was; }
}

public sealed class OutboxRow
{
    public long Id { get; set; }
    public string Type { get; set; } = "";
    public string Data { get; set; } = "";
    public string? TraceParent { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public int Failures { get; set; }
}

public sealed class RunRow
{
    public long Id { get; set; }
    public int Process { get; set; }
    public Lane Lane { get; set; }
    public string Command { get; set; } = "";
    public VideoId VideoId { get; set; }
    public int Attempt { get; set; }
    public DateTimeOffset Started { get; set; }
    public DateTimeOffset? Ended { get; set; }
    public string? Outcome { get; set; }
}

public sealed class OutboxSignal
{
    private readonly SemaphoreSlim _s = new(0, 1);
    public void Set() { try { _s.Release(); } catch (SemaphoreFullException) { } }
    public Task Wait(TimeSpan max, CancellationToken ct) => _s.WaitAsync(max, ct);
}

public sealed class Db(DbContextOptions<Db> options, OutboxSignal signal) : DbContext(options)
{
    public DbSet<Video> Videos => Set<Video>();
    public DbSet<Job> Jobs => Set<Job>();
    public DbSet<OutboxRow> Outbox => Set<OutboxRow>();
    public DbSet<RunRow> Runs => Set<RunRow>();

    protected override void ConfigureConventions(ModelConfigurationBuilder c)
    {
        c.Properties<VideoId>().HaveConversion<VideoIdConverter>();
        c.Properties<JobId>().HaveConversion<JobIdConverter>();
        c.Properties<Lane>().HaveConversion<string>();
        c.Properties<JobState>().HaveConversion<string>();
        c.Properties<VideoState>().HaveConversion<string>();
    }

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<Video>(v =>
        {
            v.ToTable("videos");
            v.Ignore(x => x.Events);
            v.Property(x => x.Id).ValueGeneratedNever();
            foreach (var name in new[] { nameof(Video.ProviderId), nameof(Video.State), nameof(Video.HasDetails), nameof(Video.HasAudio),
                nameof(Video.DownloadSeconds), nameof(Video.TranscribeSeconds), nameof(Video.FailFirst), nameof(Video.Permanent), nameof(Video.Blocking) })
                v.Property(name);
            v.HasIndex(x => x.ProviderId).IsUnique();
        });
        m.Entity<Job>(j =>
        {
            j.ToTable("jobs");
            j.Ignore(x => x.Events);
            j.Property(x => x.Id).ValueGeneratedNever();
            foreach (var name in new[] { nameof(Job.VideoId), nameof(Job.Command), nameof(Job.Data), nameof(Job.Lane), nameof(Job.State),
                nameof(Job.Attempts), nameof(Job.CreatedAt), nameof(Job.NotBefore), nameof(Job.LeaseUntil), nameof(Job.LastError),
                nameof(Job.TraceParent), nameof(Job.EarlierTraceParent) })
                j.Property(name);
            // A worker that lost its lease cannot save anything.
            j.Property(x => x.LeaseToken).IsConcurrencyToken();
            // A repeated event cannot queue the same work twice.
            j.HasIndex(x => new { x.VideoId, x.Command }).IsUnique();
            // The database itself refuses a second running job in a lane.
            j.HasIndex(x => x.Lane).IsUnique().HasFilter("\"State\" = 'Running'");
        });
        m.Entity<OutboxRow>().ToTable("outbox");
        m.Entity<RunRow>().ToTable("runs");
    }

    /// State change and outbox rows go in one transaction.
    public override async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        var entities = ChangeTracker.Entries<Entity>().Select(e => e.Entity).ToList();
        var events = entities.SelectMany(e => e.Events).ToList();
        foreach (var e in events)
            Outbox.Add(new OutboxRow
            {
                Type = e.GetType().Name, Data = JsonSerializer.Serialize(e, e.GetType()),
                TraceParent = Activity.Current?.Id, CreatedAt = DateTimeOffset.UtcNow,
            });
        entities.ForEach(e => e.ClearEvents());
        var n = await base.SaveChangesAsync(ct);
        if (events.Count > 0) signal.Set();
        return n;
    }

    private sealed class VideoIdConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<VideoId, Guid>(x => x.Value, x => new(x));
    private sealed class JobIdConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<JobId, Guid>(x => x.Value, x => new(x));
}

public sealed class Store(Db db) : IStore
{
    public async ValueTask<Video> Video(VideoId id, CancellationToken ct) =>
        await db.Videos.FindAsync([id], ct) ?? throw new InvalidOperationException($"no video {id}");

    public async ValueTask Queue<TCommand>(TCommand command, Lane lane, CancellationToken ct) where TCommand : IVideoCommand
    {
        var name = command.GetType().Name;
        if (await db.Jobs.AnyAsync(j => j.VideoId == command.VideoId && j.Command == name, ct)) return;
        db.Jobs.Add(Job.Queue(command.VideoId, name, JsonSerializer.Serialize(command, command.GetType()), lane,
            Activity.Current?.Id, DateTimeOffset.UtcNow));
    }

    public async ValueTask RetryFailedJob(VideoId id, CancellationToken ct)
    {
        var job = await db.Jobs.SingleOrDefaultAsync(j => j.VideoId == id && j.State == JobState.Failed, ct);
        job?.Retry(Activity.Current?.Id, DateTimeOffset.UtcNow);
    }
}
