using System.Diagnostics;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Videomatic.Infrastructure.Persistence.Interceptors;

/// <summary>Writes the span each new row of later work was added in, so that no handler has to.</summary>
internal sealed class TraceableEntityInterceptor : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Track(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Track(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static void Track(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        foreach (var entry in context.ChangeTracker.Entries<ITraceable>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.TrackTrace(Activity.Current?.Id);
            }
        }
    }
}
