using Microsoft.EntityFrameworkCore;

namespace StrayPetsAdoption.Web.Services.Pets;

public static class PagingExtensions
{
    /// <summary>Loads one page of an ordered query, with a page size fixed in code; out-of-range page numbers are clamped.</summary>
    public static Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> orderedQuery, int pageNumber, int pageSize) =>
        LoadPageAsync(orderedQuery, pageNumber, Math.Max(1, pageSize));

    /// <summary>Loads the page a request asked for; <see cref="PageRequest"/> has already capped its size.</summary>
    public static Task<PagedResult<T>> ToPagedResultAsync<T>(this IQueryable<T> orderedQuery, PageRequest request) =>
        LoadPageAsync(orderedQuery, request.Number, request.Size);

    /// <summary>
    /// One COUNT and one OFFSET/FETCH query (LIMIT/OFFSET in SQLite), both run by the database, so only the
    /// page's rows are read. A page past the end shows the last page.
    /// </summary>
    private static async Task<PagedResult<T>> LoadPageAsync<T>(IQueryable<T> orderedQuery, int pageNumber, int pageSize)
    {
        var total = await orderedQuery.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var page = Math.Clamp(pageNumber, 1, totalPages);
        var items = await orderedQuery.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        return new PagedResult<T>(items, total, page, totalPages) { PageSize = pageSize };
    }
}
