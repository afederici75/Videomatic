// PROTOTYPE: throwaway. This is the part a real build would keep the shape of: outbox delivery and the lane workers.
using System.Diagnostics;
using System.Text.Json;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Proto.Application;
using Proto.Domain;

namespace Proto.Host;

public static class Trace
{
    public static readonly ActivitySource Source = new("Proto");

    public static Activity? Start(string name, string? parent, string? link = null)
    {
        ActivityContext.TryParse(parent, null, out var p);
        var links = ActivityContext.TryParse(link, null, out var l) ? new[] { new ActivityLink(l) } : null;
        Activity.Current = null;
        return Source.StartActivity(name, ActivityKind.Consumer, p, links: links);
    }
}

/// The one place that wraps every event handler.
public sealed class WrappingPublisher(ILogger<WrappingPublisher> log) : INotificationPublisher
{
    public async ValueTask Publish<TNotification>(NotificationHandlers<TNotification> handlers, TNotification notification,
        CancellationToken ct) where TNotification : INotification
    {
        foreach (var handler in handlers)
        {
            using var span = Trace.Source.StartActivity("handle " + handler.GetType().Name);
            log.LogInformation("PUBLISHER wraps {Handler}", handler.GetType().Name);
            await handler.Handle(notification, ct);
        }
    }
}

public sealed class OutboxDelivery(IServiceScopeFactory scopes, OutboxSignal signal, ILogger<OutboxDelivery> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                List<long> ids;
                using (Quiet.On())
                await using (var s = scopes.CreateAsyncScope())
                    ids = await s.ServiceProvider.GetRequiredService<Db>().Outbox
                        .Where(o => o.DeliveredAt == null).OrderBy(o => o.Id).Select(o => o.Id).ToListAsync(stopping);
                foreach (var id in ids) await Deliver(id, stopping);
                await signal.Wait(TimeSpan.FromSeconds(3), stopping);
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested) { }
            catch (Exception e)
            {
                log.LogWarning("outbox check failed: {Error}", e.GetBaseException().Message);
                await Task.Delay(2000, CancellationToken.None);
            }
        }
    }

    private async Task Deliver(long id, CancellationToken ct)
    {
        await using var s = scopes.CreateAsyncScope();
        var db = s.ServiceProvider.GetRequiredService<Db>();
        OutboxRow row;
        using (Quiet.On()) row = await db.Outbox.SingleAsync(o => o.Id == id, ct);
        using var span = Trace.Start("deliver " + row.Type, row.TraceParent);
        var type = typeof(IDomainEvent).Assembly.GetType("Proto.Domain." + row.Type, throwOnError: true)!;
        var wrapper = typeof(IVideoCommand).Assembly.GetType($"Proto.Application.{row.Type}Notification", throwOnError: true)!;
        var notification = Activator.CreateInstance(wrapper, JsonSerializer.Deserialize(row.Data, type))!;
        await s.ServiceProvider.GetRequiredService<IPublisher>().Publish(notification, ct);
        row.DeliveredAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct); // the handler's changes and "delivered" together
        log.LogInformation("delivered {Type} (row {Id})", row.Type, row.Id);
    }
}

public sealed class LaneWorker(Lane lane, IServiceScopeFactory scopes, Settings settings, ILogger<LaneWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        await Task.Yield();
        while (!stopping.IsCancellationRequested)
        {
            // An exception escaping here would stop the whole app.
            try
            {
                var claimed = await Claim(stopping);
                if (claimed is null) await Task.Delay(1000, stopping);
                else await Run(claimed, stopping);
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested) { }
            catch (Exception e)
            {
                log.LogWarning("{Lane}: {Error}", lane, e.GetBaseException().Message);
                await Task.Delay(2000, CancellationToken.None);
            }
        }
    }

    private sealed record Claimed(JobId Id, Guid Token, long RunId, int Attempt, string Command, VideoId Video, string? Trace, string? Earlier);

    private async Task<Claimed?> Claim(CancellationToken ct)
    {
        using var quiet = Quiet.On();
        await using var s = scopes.CreateAsyncScope();
        var db = s.ServiceProvider.GetRequiredService<Db>();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var now = DateTimeOffset.UtcNow;
        var name = lane.ToString();

        var job = (await db.Jobs.FromSql(
            $"""SELECT * FROM jobs WHERE "Lane" = {name} AND "State" = 'Running' FOR UPDATE SKIP LOCKED""").ToListAsync(ct)).SingleOrDefault();
        if (job is not null)
        {
            if (job.LeaseUntil > now) return null; // someone is on it
            if (job.Attempts >= Job.MaxAttempts)
            {
                job.Abandon();
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                log.LogError("JOB {Command} {Id} abandoned: lease expired on the last attempt", job.Command, job.Id);
                return null;
            }
            log.LogWarning("JOB {Command} {Id} lease expired, taking it over", job.Command, job.Id);
        }
        else
        {
            job = (await db.Jobs.FromSql($"""
                SELECT * FROM jobs WHERE "Lane" = {name} AND "State" = 'Waiting' AND "NotBefore" <= {now}
                ORDER BY "CreatedAt" LIMIT 1 FOR UPDATE SKIP LOCKED
                """).ToListAsync(ct)).SingleOrDefault();
            if (job is null) return null;
        }

        job.Claim(now, settings.Lease);
        var run = new RunRow { Process = Environment.ProcessId, Lane = lane, Command = job.Command, VideoId = job.VideoId, Attempt = job.Attempts, Started = now };
        db.Runs.Add(run);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(job.Id, job.LeaseToken!.Value, run.Id, job.Attempts, job.Command, job.VideoId, job.TraceParent, job.EarlierTraceParent);
    }

    private async Task Run(Claimed c, CancellationToken stopping)
    {
        using var span = Trace.Start($"job {c.Command}", c.Trace, c.Earlier);
        span?.SetTag("video.id", c.Video.ToString());
        log.LogInformation("JOB {Command} {Id} start, attempt {Attempt}", c.Command, c.Id, c.Attempt);
        using var lost = new CancellationTokenSource();
        using var work = CancellationTokenSource.CreateLinkedTokenSource(stopping, lost.Token);
        using var done = new CancellationTokenSource();
        var renewing = Task.Run(() => Renew(c, lost, done.Token));
        try
        {
            await using var s = scopes.CreateAsyncScope();
            var db = s.ServiceProvider.GetRequiredService<Db>();
            Job job;
            using (Quiet.On()) job = await db.Jobs.SingleAsync(j => j.Id == c.Id && j.LeaseToken == c.Token, work.Token);
            var type = typeof(IVideoCommand).Assembly.GetType("Proto.Application." + job.Command, throwOnError: true)!;
            var command = JsonSerializer.Deserialize(job.Data, type)!;
            await s.ServiceProvider.GetRequiredService<ISender>().Send(command, work.Token);
            job.Succeed();
            // The work is done: save it even if a shutdown has just begun.
            await Save(db, c, "succeeded", lost.Token);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested && !lost.IsCancellationRequested)
        {
            await Record(c, "released", j => j.Release());
        }
        catch (Exception e) when (e is DbUpdateConcurrencyException || lost.IsCancellationRequested)
        {
            log.LogError("JOB {Command} {Id} lost its lease, nothing saved", c.Command, c.Id);
        }
        catch (Exception e)
        {
            await Record(c, "failed: " + e.GetBaseException().Message,
                j => j.FailAttempt(e.GetBaseException().Message, e is PermanentFailure, DateTimeOffset.UtcNow, settings.RetryDelay));
        }
        finally
        {
            done.Cancel();
            await renewing;
        }
    }

    /// A fresh scope, so nothing the failed handler changed is saved.
    private async Task Record(Claimed c, string outcome, Action<Job> change)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        await using var s = scopes.CreateAsyncScope();
        var db = s.ServiceProvider.GetRequiredService<Db>();
        var job = await db.Jobs.SingleAsync(j => j.Id == c.Id && j.LeaseToken == c.Token, limit.Token);
        change(job);
        await Save(db, c, outcome, limit.Token);
    }

    private async Task Save(Db db, Claimed c, string outcome, CancellationToken ct)
    {
        var run = await Retrying(async () => await db.Runs.FindAsync([c.RunId], ct), c, ct);
        run!.Ended = DateTimeOffset.UtcNow;
        run.Outcome = outcome;
        await Retrying(() => db.SaveChangesAsync(ct), c, ct);
        log.LogInformation("JOB {Command} {Id} {Outcome}", c.Command, c.Id, outcome);
    }

    private async Task<T> Retrying<T>(Func<Task<T>> action, Claimed c, CancellationToken ct)
    {
        while (true)
        {
            try { return await action(); }
            catch (Exception e) when (settings.PatientSave && e is not DbUpdateConcurrencyException && !ct.IsCancellationRequested)
            {
                log.LogWarning("JOB {Command} {Id} cannot save yet: {Error}", c.Command, c.Id, e.GetBaseException().Message);
                await Task.Delay(3000, ct);
            }
        }
    }

    private async Task Renew(Claimed c, CancellationTokenSource lost, CancellationToken done)
    {
        using var quiet = Quiet.On();
        while (!done.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(settings.Lease / 4, done);
                await using var s = scopes.CreateAsyncScope();
                DateTimeOffset? until = DateTimeOffset.UtcNow + settings.Lease;
                var rows = await s.ServiceProvider.GetRequiredService<Db>().Jobs
                    .Where(j => j.Id == c.Id && j.LeaseToken == c.Token)
                    .ExecuteUpdateAsync(u => u.SetProperty(j => j.LeaseUntil, until), done);
                if (done.IsCancellationRequested) return;
                if (rows == 0) { log.LogError("lease lost on {Id}", c.Id); lost.Cancel(); return; }
                log.LogInformation("lease renewed on {Id}", c.Id);
            }
            catch (OperationCanceledException) when (done.IsCancellationRequested) { }
            catch (Exception e) { log.LogWarning("renewal failed on {Id}: {Error}", c.Id, e.GetBaseException().Message); }
        }
    }
}
