using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StrayPetsAdoption.Web.Models.Common;

namespace StrayPetsAdoption.Web.Data.Interceptors;

/// <summary>Stamps CreatedAt/UpdatedAt (UTC) on every save so callers never set them.</summary>
public class AuditTimestampInterceptor(TimeProvider timeProvider) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        Stamp(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Stamp(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Stamp(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry is { State: EntityState.Added, Entity: IHasCreatedAt })
            {
                entry.Property(nameof(IHasCreatedAt.CreatedAt)).CurrentValue = now;
            }

            if (entry is { State: EntityState.Added or EntityState.Modified, Entity: IHasUpdatedAt })
            {
                entry.Property(nameof(IHasUpdatedAt.UpdatedAt)).CurrentValue = now;
            }
        }
    }
}
