// PROTOTYPE: throwaway.
using Microsoft.EntityFrameworkCore;

namespace Proto.Host;

public static class Report
{
    public static async Task Show(Db db)
    {
        var videos = await db.Videos.AsNoTracking().ToListAsync();
        var jobs = await db.Jobs.AsNoTracking().OrderBy(j => j.CreatedAt).ToListAsync();
        var runs = await db.Runs.AsNoTracking().OrderBy(r => r.Started).ToListAsync();
        var outbox = await db.Outbox.AsNoTracking().ToListAsync();
        var name = videos.ToDictionary(v => v.Id, v => v.ProviderId);
        var zero = runs.FirstOrDefault()?.Started ?? default;
        string At(DateTimeOffset? t) => t is null ? "-" : $"{(t.Value - zero).TotalSeconds,6:0.0}s";

        Console.WriteLine("VIDEOS");
        foreach (var v in videos.OrderBy(v => v.ProviderId)) Console.WriteLine($"  {v.ProviderId,-6} {v.State}");
        Console.WriteLine("JOBS");
        foreach (var j in jobs) Console.WriteLine($"  {name[j.VideoId],-6} {j.Command,-16} {j.State,-10} attempts={j.Attempts} {j.LastError}");
        Console.WriteLine("RUNS");
        foreach (var r in runs)
            Console.WriteLine($"  {At(r.Started)} -> {At(r.Ended),-7} pid={r.Process} {r.Lane,-13} {name[r.VideoId],-6} attempt={r.Attempt} {r.Outcome ?? "(never ended)"}");
        // A run that never ended was cut off by a crash, so only finished runs can be compared.
        var finished = runs.Where(r => r.Ended is not null).ToList();
        var pairs = finished.SelectMany((a, i) => finished.Skip(i + 1).Where(b => a.Started < b.Ended && b.Started < a.Ended).Select(b => (a, b))).ToList();
        Console.WriteLine($"OVERLAPS same lane={pairs.Count(p => p.a.Lane == p.b.Lane)} across lanes={pairs.Count(p => p.a.Lane != p.b.Lane)}");
        Console.WriteLine($"OUTBOX rows={outbox.Count} undelivered={outbox.Count(o => o.DeliveredAt is null)}");
    }
}
