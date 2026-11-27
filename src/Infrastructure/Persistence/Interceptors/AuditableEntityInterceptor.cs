using Microsoft.EntityFrameworkCore.Diagnostics;
using Videomatic.SharedKernel.UserContext;

namespace Videomatic.Infrastructure.Persistence.Interceptors;

/// <summary>Writes who made or changed each row, and when, so that no handler has to.</summary>
internal sealed class AuditableEntityInterceptor(IUserContext userContext, TimeProvider timeProvider)
    : SaveChangesInterceptor
{
    private readonly IUserContext _userContext = userContext ?? throw new ArgumentNullException(nameof(userContext));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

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

    private void Track(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        foreach (var entry in context.ChangeTracker.Entries<ITrackedEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.TrackCreation(_userContext.Name, _timeProvider);
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.TrackUpdate(_userContext.Name, _timeProvider);
            }
        }
    }
}
