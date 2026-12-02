using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Pets;

public class PetCatalogService(ApplicationDbContext db) : IPetCatalogService
{
    public const int PageSize = 12;

    public async Task<PagedResult<Pet>> SearchAsync(PetSearchCriteria criteria, string? viewerId = null)
    {
        var query = ApplyFilters(db.Pets.AsNoTracking().PubliclyVisible(), criteria);
        if (criteria.SavedOnly && viewerId is not null)
        {
            query = query.Where(p => db.SavedPets.Any(s => s.PetId == p.Id && s.UserId == viewerId));
        }

        return await query
            .Include(p => p.Rescuer)
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .ToPagedResultAsync(criteria.PageNumber, PageSize);
    }

    public async Task<IReadOnlyList<Pet>> LatestAsync(int count) => await Open(db.Pets.AsNoTracking().PubliclyVisible())
        .Include(p => p.Rescuer)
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

    private static IQueryable<Pet> Open(IQueryable<Pet> pets) =>
        pets.Where(p => p.Status == PetStatus.Available || p.Status == PetStatus.NeedsFoster || p.Status == PetStatus.Pending);

    /// <summary>Public listings for everyone; owners also see their own hidden ones (removed, archived or suspended).</summary>
    public async Task<Pet?> FindAsync(int petId, string? viewerId)
    {
        var pet = await db.Pets
            .IncludingRemovedPets()
            .AsNoTracking()
            .Include(p => p.Rescuer)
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

    private static IQueryable<Pet> ApplyFilters(IQueryable<Pet> query, PetSearchCriteria criteria)
    {
        if (!string.IsNullOrWhiteSpace(criteria.Search))
        {
            var text = criteria.Search.Trim();
            query = query.Where(p => p.Name.Contains(text)
                || (p.Breed != null && p.Breed.Contains(text))
                || p.Story.Contains(text));
        }

        // The most specific level chosen decides. Listings from before PSGC locations have only free text, which
        // still matches a chosen province or city by name.
        if (criteria.CityOrMunicipality is { Length: > 0 } city)
        {
            var province = criteria.Province;
            const string cityOf = "City of ";
            var bareCity = city.StartsWith(cityOf, StringComparison.Ordinal) ? city[cityOf.Length..] : city;
            query = query.Where(p => (p.CityOrMunicipality == city && p.Province == province)
                || (p.Region == null && p.Location.Contains(bareCity)));
        }
        else if (criteria.Province is { Length: > 0 } province)
        {
            query = query.Where(p => p.Province == province || (p.Region == null && p.Location.Contains(province)));
        }
        else if (criteria.Region is { Length: > 0 } region)
        {
            query = query.Where(p => p.Region == region);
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

        if (criteria.SpayedNeutered)
        {
            query = query.Where(p => p.IsSpayedNeutered);
        }

        return query;
    }
}
