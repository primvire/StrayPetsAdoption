using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Services.SavedPets;

public enum SavedAlertCreateStatus
{
    Created,
    Duplicate,
    NoFilters,
    InvalidLocation,
    LimitReached,
    NotAllowed,
}

public record SavedAlertCreateResult(SavedAlertCreateStatus Status, SavedSearchAlert? Alert = null);

public interface ISavedSearchAlertService
{
    Task<IReadOnlyList<SavedSearchAlert>> ListAsync(string userId);

    Task<SavedAlertCreateResult> CreateAsync(string userId, PetSearchCriteria criteria);

    Task<bool> SetActiveAsync(string userId, int alertId, bool active);

    Task<bool> DeleteAsync(string userId, int alertId);

    /// <summary>Sends at most one email per matching subscriber for a newly listed pet. Never throws on email failure.</summary>
    Task<int> NotifyMatchingAsync(int petId);
}

public class SavedSearchAlertService(
    ApplicationDbContext db,
    IPhilippineAddressDirectory addresses,
    IAdoptionNotifier notifier,
    TimeProvider clock) : ISavedSearchAlertService
{
    public Task<IReadOnlyList<SavedSearchAlert>> ListAsync(string userId) => db.SavedSearchAlerts
        .AsNoTracking()
        .Where(a => a.UserId == userId)
        .OrderByDescending(a => a.CreatedAt)
        .ThenByDescending(a => a.Id)
        .ToListAsync()
        .ContinueWith<IReadOnlyList<SavedSearchAlert>>(t => t.Result, TaskScheduler.Default);

    public async Task<SavedAlertCreateResult> CreateAsync(string userId, PetSearchCriteria criteria)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId);
        if (user is null || user.IsSuspended || user.Role is null)
        {
            return new SavedAlertCreateResult(SavedAlertCreateStatus.NotAllowed);
        }

        if (!criteria.NormalizeLocation(addresses))
        {
            return new SavedAlertCreateResult(SavedAlertCreateStatus.InvalidLocation);
        }

        if (!criteria.HasAlertableFilters)
        {
            return new SavedAlertCreateResult(SavedAlertCreateStatus.NoFilters);
        }

        var candidate = SavedSearchAlert.FromCriteria(userId, criteria, clock.GetUtcNow());
        var existing = await db.SavedSearchAlerts
            .Where(a => a.UserId == userId)
            .ToListAsync();

        var duplicate = existing.FirstOrDefault(a => a.HasSameFiltersAs(candidate));
        if (duplicate is not null)
        {
            if (!duplicate.IsActive)
            {
                duplicate.SetActive(true);
                await db.SaveChangesAsync();
            }

            return new SavedAlertCreateResult(SavedAlertCreateStatus.Duplicate, duplicate);
        }

        if (existing.Count >= SavedSearchAlert.MaxPerUser)
        {
            return new SavedAlertCreateResult(SavedAlertCreateStatus.LimitReached);
        }

        db.SavedSearchAlerts.Add(candidate);
        await db.SaveChangesAsync();
        return new SavedAlertCreateResult(SavedAlertCreateStatus.Created, candidate);
    }

    public async Task<bool> SetActiveAsync(string userId, int alertId, bool active)
    {
        var alert = await db.SavedSearchAlerts.SingleOrDefaultAsync(a => a.Id == alertId && a.UserId == userId);
        if (alert is null)
        {
            return false;
        }

        alert.SetActive(active);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(string userId, int alertId)
    {
        var alert = await db.SavedSearchAlerts.SingleOrDefaultAsync(a => a.Id == alertId && a.UserId == userId);
        if (alert is null)
        {
            return false;
        }

        db.SavedSearchAlerts.Remove(alert);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<int> NotifyMatchingAsync(int petId)
    {
        var pet = await db.Pets.AsNoTracking().SingleOrDefaultAsync(p => p.Id == petId);
        if (pet is null || !pet.IsPosted || pet.IsArchived || pet.IsClosed)
        {
            return 0;
        }

        // Prefilter coarse attributes in SQL; exact search text, location hierarchy and flags run in C#.
        var candidates = await db.SavedSearchAlerts
            .Include(a => a.User)
            .Where(a => a.IsActive
                && a.UserId != pet.RescuerId
                && a.User != null
                && !a.User.IsSuspended
                && a.User.EmailConfirmed
                && a.User.Role != null
                && (a.Species == null || a.Species == pet.Species)
                && (a.Size == null || a.Size == pet.Size)
                && (a.Sex == null || a.Sex == pet.Sex)
                && (a.Region == null || a.Region == pet.Region))
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();

        var sent = 0;
        var now = clock.GetUtcNow();
        foreach (var group in candidates.Where(a => a.Matches(pet)).GroupBy(a => a.UserId))
        {
            var representative = group.First();
            if (await notifier.SavedSearchMatchAsync(pet.Id, representative.UserId, representative.Name))
            {
                foreach (var alert in group)
                {
                    alert.MarkNotified(now);
                }

                sent++;
            }
        }

        if (sent > 0)
        {
            await db.SaveChangesAsync();
        }

        return sent;
    }
}
