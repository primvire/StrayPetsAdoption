using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;

namespace StrayPetsAdoption.Web.Services.Pets;

/// <param name="addresses">Lets the location filter also find older listings that have only free text; optional.</param>
public class PetCatalogService(ApplicationDbContext db, IPhilippineAddressDirectory? addresses = null) : IPetCatalogService
{
    public const int PageSize = 12;

    public async Task<PagedResult<Pet>> SearchAsync(PetSearchCriteria criteria, string? viewerId = null)
    {
        var query = ApplyFilters(db.Pets.AsNoTracking().PubliclyVisible(), criteria);
        query = await ApplyLocationAsync(query, criteria);
        if (criteria.SavedOnly && viewerId is not null)
        {
            query = query.Where(p => db.SavedPets.Any(s => s.PetId == p.Id && s.UserId == viewerId));
        }

        query = query.Include(p => p.Rescuer).ThenInclude(r => r!.Profile).Include(p => p.Photos);
        IOrderedQueryable<Pet> ordered = criteria.Sort switch
        {
            PetSortOrder.NeedsFosterFirst => query
                .OrderByDescending(p => p.Status == PetStatus.NeedsFoster)
                .ThenBy(p => p.Status == PetStatus.Available ? 0 : p.Status == PetStatus.Pending ? 1 : 2)
                .ThenByDescending(p => p.CreatedAt)
                .ThenByDescending(p => p.Id),
            PetSortOrder.Youngest => query
                .OrderBy(p => p.AgeMonths)
                .ThenByDescending(p => p.CreatedAt)
                .ThenByDescending(p => p.Id),
            PetSortOrder.Oldest => query
                .OrderByDescending(p => p.AgeMonths)
                .ThenByDescending(p => p.CreatedAt)
                .ThenByDescending(p => p.Id),
            PetSortOrder.MostSaved => query
                .OrderByDescending(p => db.SavedPets.Count(s => s.PetId == p.Id && !s.User!.IsSuspended))
                .ThenByDescending(p => p.CreatedAt)
                .ThenByDescending(p => p.Id),
            _ => query
                .OrderByDescending(p => p.CreatedAt)
                .ThenByDescending(p => p.Id),
        };

        return await ordered.ToPagedResultAsync(criteria.PageNumber, PageSize);
    }

    public async Task<IReadOnlyList<Pet>> LatestAsync(int count) => await Open(db.Pets.AsNoTracking().PubliclyVisible())
        .Include(p => p.Rescuer).ThenInclude(r => r!.Profile)
        .OrderByDescending(p => p.CreatedAt)
        .ThenByDescending(p => p.Id)
        .Take(count)
        .ToListAsync();

    public async Task<IReadOnlyList<Pet>> OpenByRescuerAsync(string rescuerId, int count) =>
        await Open(db.Pets.AsNoTracking().PubliclyVisible().Where(p => p.RescuerId == rescuerId))
            .Include(p => p.Rescuer)
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Take(count)
            .ToListAsync();

    public async Task<IReadOnlyList<Pet>> NeedingFosterAsync(int count) =>
        await db.Pets.AsNoTracking().PubliclyVisible()
            .Where(p => p.Status == PetStatus.NeedsFoster)
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Take(count)
            .ToListAsync();

    public async Task<IReadOnlyList<FeaturedRescuer>> FeaturedRescuersAsync(int count)
    {
        // Verified as ApplicationUser.IsVerified says, which EF cannot translate itself.
        var top = await Open(db.Pets.AsNoTracking().PubliclyVisible())
            .Where(p => p.Rescuer!.Role != null
                && p.Rescuer.IdVerificationStatus == IdVerificationStatus.Approved
                && (p.Rescuer.Role != UserRole.Shelter || p.Rescuer.ShelterVerificationStatus == ShelterVerificationStatus.Approved))
            .GroupBy(p => p.RescuerId)
            .Select(g => new { RescuerId = g.Key, OpenPets = g.Count() })
            .OrderByDescending(g => g.OpenPets)
            .ThenBy(g => g.RescuerId)
            .Take(count)
            .ToListAsync();

        var ids = top.Select(t => t.RescuerId).ToList();
        var users = await db.Users.AsNoTracking()
            .Include(u => u.Profile)
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id);
        return top.Where(t => users.ContainsKey(t.RescuerId))
            .Select(t => new FeaturedRescuer(users[t.RescuerId], t.OpenPets))
            .ToList();
    }

    private static IQueryable<Pet> Open(IQueryable<Pet> pets) =>
        pets.Where(p => p.Status == PetStatus.Available || p.Status == PetStatus.NeedsFoster || p.Status == PetStatus.Pending);

    /// <summary>Public listings for everyone; owners also see their own hidden ones (removed, archived or suspended).</summary>
    public async Task<IReadOnlyList<ActiveCityCount>> ActiveCitiesAsync(int maxCount = 8)
    {
        var rows = await Open(db.Pets.AsNoTracking().PubliclyVisible())
            .Where(p => p.Region != null && p.Province != null && p.CityOrMunicipality != null)
            .GroupBy(p => new { p.Region, p.Province, p.CityOrMunicipality })
            .Select(g => new { g.Key.Region, g.Key.Province, g.Key.CityOrMunicipality, OpenPets = g.Count() })
            .OrderByDescending(c => c.OpenPets)
            .ThenBy(c => c.CityOrMunicipality)
            .Take(maxCount)
            .ToListAsync();

        return rows
            .Select(r => new ActiveCityCount(r.Region!, r.Province!, r.CityOrMunicipality!, r.OpenPets))
            .ToList();
    }

    public Task<ViewerLocation?> ViewerLocationAsync(string userId) => db.UserProfiles
        .AsNoTracking()
        .Where(p => p.UserId == userId
            && !string.IsNullOrEmpty(p.Region)
            && !string.IsNullOrEmpty(p.Province)
            && !string.IsNullOrEmpty(p.CityOrMunicipality))
        .Select(p => new ViewerLocation(p.Region!, p.Province!, p.CityOrMunicipality!))
        .SingleOrDefaultAsync();

    public async Task<Pet?> FindAsync(int petId, string? viewerId)
    {
        var pet = await db.Pets
            .IncludingRemovedPets()
            .AsNoTracking()
            .Include(p => p.Rescuer)
                .ThenInclude(u => u!.Profile)
            .Include(p => p.Photos)
            .SingleOrDefaultAsync(p => p.Id == petId);
        if (pet is null)
        {
            return null;
        }

        var visible = (viewerId is not null && pet.RescuerId == viewerId)
            || await db.Pets.PubliclyVisible().AnyAsync(p => p.Id == petId);
        return visible ? pet : null;
    }

    /// <summary>
    /// The most specific level chosen decides. Listings from before PSGC locations have only free text: each is
    /// matched by where <see cref="LegacyLocationResolver"/> places it, so "Quezon City" is never taken for the
    /// province of Quezon and "Manila Bay" never for the municipality of Bay.
    /// </summary>
    private async Task<IQueryable<Pet>> ApplyLocationAsync(IQueryable<Pet> query, PetSearchCriteria criteria)
    {
        if (criteria.Region is not { Length: > 0 } region)
        {
            return query;
        }

        var province = string.IsNullOrEmpty(criteria.Province) ? null : criteria.Province;
        var city = province is null || string.IsNullOrEmpty(criteria.CityOrMunicipality) ? null : criteria.CityOrMunicipality;

        List<int> older = [];
        if (addresses is not null)
        {
            var resolver = LegacyLocationResolver.For(addresses);
            var candidates = await db.Pets.AsNoTracking().PubliclyVisible()
                .Where(p => p.Region == null)
                .Select(p => new { p.Id, p.Location })
                .ToListAsync();
            older = candidates
                .Where(p => resolver.Resolve(p.Location) is { } place
                    && place.Region == region
                    && (province is null || place.Province == province)
                    && (city is null || place.CityOrMunicipality == city))
                .Select(p => p.Id)
                .ToList();
        }

        return city is not null ? query.Where(p => (p.CityOrMunicipality == city && p.Province == province) || older.Contains(p.Id))
            : province is not null ? query.Where(p => (p.Province == province && p.Region == region) || older.Contains(p.Id))
            : query.Where(p => p.Region == region || older.Contains(p.Id));
    }

    private static IQueryable<Pet> ApplyFilters(IQueryable<Pet> query, PetSearchCriteria criteria)
    {
        if (!string.IsNullOrWhiteSpace(criteria.Search))
        {
            // Name, breed, story or place ("City, Province"); a species word such as "puppies" also finds that species.
            var text = criteria.Search.Trim();
            var spoken = PetSearchCriteria.SpeciesFromText(text);
            query = spoken is { } wanted
                ? query.Where(p => p.Species == wanted
                    || p.Name.Contains(text)
                    || (p.Breed != null && p.Breed.Contains(text))
                    || p.Story.Contains(text)
                    || p.Location.Contains(text))
                : query.Where(p => p.Name.Contains(text)
                    || (p.Breed != null && p.Breed.Contains(text))
                    || p.Story.Contains(text)
                    || p.Location.Contains(text));
        }

        if (criteria.Species is { } species)
        {
            query = query.Where(p => p.Species == species);
        }

        if (criteria.MinAgeMonths is { } minAge)
        {
            query = query.Where(p => p.AgeMonths >= minAge);
        }

        if (criteria.MaxAgeMonths is { } maxAge)
        {
            query = query.Where(p => p.AgeMonths <= maxAge);
        }

        if (criteria.Size is { } size)
        {
            query = query.Where(p => p.Size == size);
        }

        if (criteria.Sex is { } sex)
        {
            query = query.Where(p => p.Sex == sex);
        }

        if (criteria.Status is { } status)
        {
            query = query.Where(p => p.Status == status);
        }
        else if (!criteria.SavedOnly)
        {
            // Adopted and reunited pets move to the Adopted Archive instead of cluttering active Browse Pets.
            query = Open(query);
        }

        if (criteria.SpayedNeutered)
        {
            query = query.Where(p => p.IsSpayedNeutered);
        }

        if (criteria.SelectedTraitsMask is var mask and not PersonalityTraits.None)
        {
            query = query.Where(p => (p.PersonalityTraits & mask) == mask);
        }

        return query;
    }
}
