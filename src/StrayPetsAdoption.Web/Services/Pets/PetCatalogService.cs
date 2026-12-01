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
            : visible.Union(db.Pets.Where(p => p.RescuerId == viewerId));

        return query.AsNoTracking().Include(p => p.Rescuer).SingleOrDefaultAsync(p => p.Id == petId);
    }

    private static IQueryable<Pet> ApplyFilters(IQueryable<Pet> query, PetSearchCriteria criteria)
    {
        if (!string.IsNullOrWhiteSpace(criteria.Search))
        {
            var text = TextSearch.Contains(criteria.Search);
            query = query.Where(p => EF.Functions.ILike(p.Name, text, TextSearch.Escape)
                || (p.Breed != null && EF.Functions.ILike(p.Breed, text, TextSearch.Escape))
                || EF.Functions.ILike(p.Description, text, TextSearch.Escape));
        }

        if (!string.IsNullOrWhiteSpace(criteria.Location))
        {
            var location = TextSearch.Contains(criteria.Location);
            query = query.Where(p => EF.Functions.ILike(p.Location, location, TextSearch.Escape));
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
