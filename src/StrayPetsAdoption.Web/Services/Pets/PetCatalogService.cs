using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Pets;

public class PetCatalogService(ApplicationDbContext db) : IPetCatalogService
{
    public const int PageSize = 12;

    public async Task<PagedResult<Pet>> SearchAsync(PetSearchCriteria criteria)
    {
        var query = ApplyFilters(db.Pets.AsNoTracking().PubliclyVisible(), criteria);

        return await query
            .Include(p => p.Rescuer)
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .ToPagedResultAsync(criteria.PageNumber, PageSize);
    }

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

        if (!string.IsNullOrWhiteSpace(criteria.Location))
        {
            var location = criteria.Location.Trim();
            query = query.Where(p => p.Location.Contains(location));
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

        if (criteria.GoodWithKids)
        {
            query = query.Where(p => p.GoodWithKids == Compatibility.Yes);
        }

        if (criteria.GoodWithCats)
        {
            query = query.Where(p => p.GoodWithCats == Compatibility.Yes);
        }

        if (criteria.GoodWithDogs)
        {
            query = query.Where(p => p.GoodWithDogs == Compatibility.Yes);
        }

        return query;
    }
}
