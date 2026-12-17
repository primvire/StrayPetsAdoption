using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Services.SavedPets;

public interface ISavedPetService
{
    /// <summary>Saves or unsaves a pet. Repeating either is harmless, so a retried request changes nothing.</summary>
    Task<SaveResult> SetAsync(string userId, int petId, bool save);

    /// <summary>Visible saved pets, for the navbar badge.</summary>
    Task<int> CountAsync(string userId);

    /// <summary>Which of these pets the member saved, for the hearts on a page of cards.</summary>
    Task<IReadOnlySet<int>> SavedAmongAsync(string userId, IEnumerable<int> petIds);

    Task<SavedPetsPage> ListAsync(string userId, SavedPetQuery query);

    /// <summary>The most recently saved pets, for the home page strip.</summary>
    Task<IReadOnlyList<Pet>> RecentAsync(string userId, int count);

    Task<SaveResult> SetTagAsync(string userId, int petId, SavedPetTag tag);

    Task<SaveResult> SetNoteAsync(string userId, int petId, string? note);

    /// <returns>What was removed, for "Undo".</returns>
    Task<IReadOnlyList<SavedSnapshot>> RemoveAsync(string userId, IEnumerable<int> petIds);

    /// <summary>Removes saved pets that were adopted or went home to their owner.</summary>
    Task<IReadOnlyList<SavedSnapshot>> ClearAdoptedAsync(string userId);

    /// <summary>"Undo": puts removed saves back with their tag, note and time, within the same rules as saving.</summary>
    Task<int> RestoreAsync(string userId, IEnumerable<SavedSnapshot> snapshots);

    /// <summary>2 or 3 of the member's own saved pets, in the order asked; null for any other number or pet.</summary>
    Task<IReadOnlyList<SavedPetItem>?> CompareAsync(string userId, IReadOnlyList<int> petIds);

    /// <summary>How many active members saved each pet.</summary>
    Task<IReadOnlyDictionary<int, int>> SaveCountsAsync(IEnumerable<int> petIds);

    /// <summary>Saves by active members across all of the rescuer's pets that are not archived, and the most saved.</summary>
    Task<RescuerSaveInsights> RescuerInsightsAsync(string rescuerId);

    /// <summary>Saves by active members across the rescuer's public listings, for their profile.</summary>
    Task<int> PublicSavesForRescuerAsync(string rescuerId);
}

public class SavedPetService(ApplicationDbContext db, TimeProvider timeProvider) : ISavedPetService
{
    public const int PageSize = 12;

    /// <summary>
    /// The member's saves the member can see: the pet is public (not archived, owner not suspended); removed
    /// listings are hidden by the query filter. Hidden saves are kept and come back with the listing.
    /// </summary>
    private IQueryable<SavedPet> Visible(string userId) => db.SavedPets
        .Where(s => s.UserId == userId
            && !s.Pet!.IsArchived
            && s.Pet.ApprovalStatus == ListingApprovalStatus.Approved
            && !s.Pet.Rescuer!.IsSuspended);

    /// <summary>
    /// Saves that count for "Saved by N people": by any member (adopter, rescuer or shelter) who is not suspended,
    /// never the pet's own owner. Administrators cannot save.
    /// </summary>
    private IQueryable<SavedPet> ByActiveMembers => db.SavedPets
        .AsNoTracking()
        .Where(s => s.User!.Role != null && !s.User.IsSuspended && s.UserId != s.Pet!.RescuerId);

    public Task<int> CountAsync(string userId) => Visible(userId).CountAsync();

    public async Task<SaveResult> SetAsync(string userId, int petId, bool save)
    {
        if (!save)
        {
            await db.SavedPets.IncludingRemovedPets().Where(s => s.UserId == userId && s.PetId == petId).ExecuteDeleteAsync();
            return new SaveResult(SaveStatus.Unsaved, await CountAsync(userId));
        }

        await using var transaction = await db.Database.BeginTransactionAsync();

        // One member's saves are counted and added one at a time, so two quick taps cannot pass the limit.
        await db.LockUserAsync(userId);
        var refusal = await CheckAsync(userId, petId);
        if (refusal is not null)
        {
            return new SaveResult(refusal.Value, await CountAsync(userId), SaveResult.MessageFor(refusal.Value));
        }

        if (!await db.SavedPets.AnyAsync(s => s.UserId == userId && s.PetId == petId))
        {
            if (await CountAsync(userId) >= SavedPet.MaxPerUser)
            {
                return new SaveResult(SaveStatus.LimitReached, await CountAsync(userId), SaveResult.MessageFor(SaveStatus.LimitReached));
            }

            db.SavedPets.Add(SavedPet.Create(userId, petId, timeProvider.GetUtcNow()));
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (ex.IsUniqueViolation())
            {
                // Saved by a request a moment ago: the outcome is the same.
                db.ChangeTracker.Clear();
            }
        }

        await transaction.CommitAsync();
        return new SaveResult(SaveStatus.Saved, await CountAsync(userId));
    }

    /// <summary>Why this member may not save this pet, or null if they may.</summary>
    private async Task<SaveStatus?> CheckAsync(string userId, int petId)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId);
        if (user is null || user.Role is null || user.IsSuspended)
        {
            return SaveStatus.NotAllowed;
        }

        var pet = await db.Pets.AsNoTracking().PubliclyVisible().SingleOrDefaultAsync(p => p.Id == petId);
        return pet is null ? SaveStatus.NotFound
            : pet.RescuerId == userId ? SaveStatus.NotAllowed
            : null;
    }

    public async Task<IReadOnlySet<int>> SavedAmongAsync(string userId, IEnumerable<int> petIds)
    {
        var ids = petIds.Distinct().ToList();
        return ids.Count == 0
            ? new HashSet<int>()
            : (await db.SavedPets.Where(s => s.UserId == userId && ids.Contains(s.PetId)).Select(s => s.PetId).ToListAsync()).ToHashSet();
    }

    public async Task<SavedPetsPage> ListAsync(string userId, SavedPetQuery query)
    {
        var saves = Visible(userId).AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var text = query.Search.Trim();
            saves = saves.Where(s => s.Pet!.Name.Contains(text)
                || (s.Pet.Breed != null && s.Pet.Breed.Contains(text))
                || s.Pet.Location.Contains(text)
                || (s.Note != null && s.Note.Contains(text)));
        }

        if (query.Tag is { } tag and not SavedPetTag.None)
        {
            saves = saves.Where(s => s.Tag == tag);
        }

        if (query.AvailableOnly)
        {
            saves = saves.Where(s => s.Pet!.Status == PetStatus.Available || s.Pet.Status == PetStatus.NeedsFoster);
        }

        var ordered = query.Sort switch
        {
            SavedSort.AvailableFirst => saves
                .OrderBy(s => s.Pet!.Status == PetStatus.Available || s.Pet.Status == PetStatus.NeedsFoster ? 0
                    : s.Pet.Status == PetStatus.Pending ? 1 : 2)
                .ThenByDescending(s => s.SavedAt),
            SavedSort.YoungestFirst => saves.OrderBy(s => s.Pet!.AgeMonths).ThenByDescending(s => s.SavedAt),
            _ => saves.OrderByDescending(s => s.SavedAt),
        };

        var page = await ordered
            .ThenBy(s => s.Id)
            .Include(s => s.Pet!.Rescuer)
            .ToPagedResultAsync(query.PageNumber, PageSize);

        var profile = await db.UserProfiles.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == userId);
        var items = await ToItemsAsync(userId, page.Items, profile);
        var openPets = await Visible(userId)
            .AsNoTracking()
            .Where(s => s.Pet!.Status == PetStatus.Available || s.Pet.Status == PetStatus.NeedsFoster)
            .OrderByDescending(s => s.SavedAt)
            .Select(s => s.Pet!)
            .ToListAsync();

        return new SavedPetsPage(
            new PagedResult<SavedPetItem>(items, page.TotalCount, page.PageNumber, page.TotalPages),
            profile?.CityOrMunicipality is not null,
            openPets,
            await CountAsync(userId));
    }

    private async Task<IReadOnlyList<SavedPetItem>> ToItemsAsync(string userId, IReadOnlyList<SavedPet> saves, UserProfile? profile)
    {
        var petIds = saves.Select(s => s.PetId).ToList();
        var applications = await db.AdoptionApplications
            .IncludingRemovedPets()
            .AsNoTracking()
            .Where(a => a.AdopterId == userId && petIds.Contains(a.PetId))
            .Select(a => new { a.PetId, a.Status, a.Id })
            .ToListAsync();

        // The application that matters: approved, else pending, else the latest.
        ApplicationStatus? MyApplication(int petId) => applications
            .Where(a => a.PetId == petId)
            .OrderBy(a => a.Status == ApplicationStatus.Approved ? 0 : a.Status == ApplicationStatus.Pending ? 1 : 2)
            .ThenByDescending(a => a.Id)
            .Select(a => (ApplicationStatus?)a.Status)
            .FirstOrDefault();

        return saves.Select(s => new SavedPetItem(
                s,
                s.Pet!,
                MyApplication(s.PetId),
                profile?.CityOrMunicipality is not null
                    && s.Pet!.CityOrMunicipality == profile.CityOrMunicipality
                    && s.Pet.Province == profile.Province))
            .ToList();
    }

    public async Task<IReadOnlyList<Pet>> RecentAsync(string userId, int count) =>
        (await Visible(userId)
            .AsNoTracking()
            .Include(s => s.Pet!.Rescuer)
            .OrderByDescending(s => s.SavedAt)
            .ThenByDescending(s => s.Id)
            .Take(count)
            .ToListAsync())
        .Select(s => s.Pet!)
        .ToList();

    public Task<SaveResult> SetTagAsync(string userId, int petId, SavedPetTag tag) =>
        UpdateAsync(userId, petId, saved =>
        {
            saved.SetTag(tag);
            return true;
        });

    public Task<SaveResult> SetNoteAsync(string userId, int petId, string? note) =>
        UpdateAsync(userId, petId, saved => saved.SetNote(note));

    private async Task<SaveResult> UpdateAsync(string userId, int petId, Func<SavedPet, bool> change)
    {
        var saved = await Visible(userId).SingleOrDefaultAsync(s => s.PetId == petId);
        if (saved is null)
        {
            return new SaveResult(SaveStatus.NotFound, await CountAsync(userId), "This pet is not in your saved pets.");
        }

        if (!change(saved))
        {
            return new SaveResult(SaveStatus.Invalid, await CountAsync(userId), SaveResult.MessageFor(SaveStatus.Invalid));
        }

        await db.SaveChangesAsync();
        return new SaveResult(SaveStatus.Updated, await CountAsync(userId));
    }

    public async Task<IReadOnlyList<SavedSnapshot>> RemoveAsync(string userId, IEnumerable<int> petIds)
    {
        var ids = petIds.Distinct().ToList();
        return await RemoveWhereAsync(Visible(userId).Where(s => ids.Contains(s.PetId)));
    }

    public Task<IReadOnlyList<SavedSnapshot>> ClearAdoptedAsync(string userId) => RemoveWhereAsync(
        Visible(userId).Where(s => s.Pet!.Status == PetStatus.Adopted || s.Pet.Status == PetStatus.Reunited));

    private async Task<IReadOnlyList<SavedSnapshot>> RemoveWhereAsync(IQueryable<SavedPet> saves)
    {
        var removed = await saves.ToListAsync();
        db.SavedPets.RemoveRange(removed);
        await db.SaveChangesAsync();
        return removed.Select(s => new SavedSnapshot(s.PetId, s.Tag, s.Note, s.SavedAt)).ToList();
    }

    public async Task<int> RestoreAsync(string userId, IEnumerable<SavedSnapshot> snapshots)
    {
        var now = timeProvider.GetUtcNow();
        var restored = 0;
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.LockUserAsync(userId);
        foreach (var snapshot in snapshots.DistinctBy(s => s.PetId).Take(SavedPet.MaxPerUser))
        {
            if (await CheckAsync(userId, snapshot.PetId) is not null
                || await db.SavedPets.AnyAsync(s => s.UserId == userId && s.PetId == snapshot.PetId)
                || await CountAsync(userId) >= SavedPet.MaxPerUser)
            {
                continue;
            }

            // The time comes from the browser's copy of the member's own save; a time in the future is not kept.
            var saved = SavedPet.Create(userId, snapshot.PetId, snapshot.SavedAt > now ? now : snapshot.SavedAt, snapshot.Tag);
            if (!saved.SetNote(snapshot.Note))
            {
                continue;
            }

            db.SavedPets.Add(saved);
            await db.SaveChangesAsync();
            restored++;
        }

        await transaction.CommitAsync();
        return restored;
    }

    public async Task<IReadOnlyList<SavedPetItem>?> CompareAsync(string userId, IReadOnlyList<int> petIds)
    {
        var ids = petIds.Distinct().ToList();
        if (ids.Count is < 2 or > 3)
        {
            return null;
        }

        var saves = await Visible(userId)
            .AsNoTracking()
            .Include(s => s.Pet!.Rescuer)
            .Where(s => ids.Contains(s.PetId))
            .ToListAsync();
        if (saves.Count != ids.Count)
        {
            return null;
        }

        var profile = await db.UserProfiles.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == userId);
        var items = await ToItemsAsync(userId, saves, profile);
        return items.OrderBy(i => ids.IndexOf(i.Pet.Id)).ToList();
    }

    public async Task<IReadOnlyDictionary<int, int>> SaveCountsAsync(IEnumerable<int> petIds)
    {
        var ids = petIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<int, int>();
        }

        return await ByActiveMembers
            .IncludingRemovedPets()
            .Where(s => ids.Contains(s.PetId))
            .GroupBy(s => s.PetId)
            .Select(g => new { PetId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.PetId, g => g.Count);
    }

    public async Task<RescuerSaveInsights> RescuerInsightsAsync(string rescuerId)
    {
        var counts = await ByActiveMembers
            .IncludingRemovedPets()
            .Where(s => s.Pet!.RescuerId == rescuerId && !s.Pet.IsArchived)
            .GroupBy(s => new { s.PetId, s.Pet!.Name })
            .Select(g => new { g.Key.PetId, g.Key.Name, Count = g.Count() })
            .ToListAsync();
        var top = counts.OrderByDescending(c => c.Count).ThenBy(c => c.PetId).FirstOrDefault();
        return new RescuerSaveInsights(counts.Sum(c => c.Count), top?.PetId, top?.Name, top?.Count ?? 0);
    }

    public Task<int> PublicSavesForRescuerAsync(string rescuerId) => ByActiveMembers
        .Where(s => s.Pet!.RescuerId == rescuerId
            && !s.Pet.IsArchived
            && s.Pet.ApprovalStatus == ListingApprovalStatus.Approved
            && !s.Pet.Rescuer!.IsSuspended)
        .CountAsync();
}
