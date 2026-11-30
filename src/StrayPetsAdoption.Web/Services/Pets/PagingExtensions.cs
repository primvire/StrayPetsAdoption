using Microsoft.EntityFrameworkCore;

namespace StrayPetsAdoption.Web.Services.Pets;

public static class PagingExtensions
{
    /// <summary>Loads one page of an ordered query; out-of-range page numbers are clamped.</summary>
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> orderedQuery, int pageNumber, int pageSize)
    {
        var total = await orderedQuery.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var page = Math.Clamp(pageNumber, 1, totalPages);
        var items = await orderedQuery.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        return new PagedResult<T>(items, total, page, totalPages);
    }
}
