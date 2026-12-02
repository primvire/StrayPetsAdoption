using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;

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

    public Task<Pet?> FindAsync(int petId, string? viewerId)
    {
        var visible = db.Pets.PubliclyVisible();
        var query = viewerId is null
            ? visible
            : visible.Union(db.Pets.IncludingRemovedPets().Where(p => p.RescuerId == viewerId)); // owners see their removed listings

        return query.AsNoTracking().Include(p => p.Rescuer).SingleOrDefaultAsync(p => p.Id == petId);
    }

    private static IQueryable<Pet> ApplyFilters(IQueryable<Pet> query, PetSearchCriteria criteria)
    {
        if (!string.IsNullOrWhiteSpace(criteria.Search))
        {
            var text = criteria.Search.Trim();
            query = query.Where(p => p.Name.Contains(text)
                || (p.Breed != null && p.Breed.Contains(text))
                || p.Description.Contains(text));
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

        return query;
    }
}
