using Microsoft.AspNetCore.Routing;
using StrayPetsAdoption.Web.Areas.Admin.ViewModels;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.ViewModels.Shared;

/// <summary>
/// Model for the shared <c>_Pagination.cshtml</c> component. Produces numbered page pills with ellipsis
/// truncation via <see cref="PageWindow"/> while preserving each page's exact query/route parameters.
/// </summary>
public sealed class PaginationModel
{
    public required int PageNumber { get; init; }
    public required int TotalPages { get; init; }
    public required Func<int, string> PageUrl { get; init; }
    public int? FirstItem { get; init; }
    public int? LastItem { get; init; }
    public int? TotalCount { get; init; }
    public string? ItemLabel { get; init; }
    public string? CssClass { get; init; }
    public string AriaLabel { get; init; } = "Pagination";

    public IReadOnlyList<int?> PageNumbers => PageWindow.For(PageNumber, TotalPages);

    public bool HasRange => FirstItem is > 0 && LastItem is >= 1 && LastItem >= FirstItem && TotalCount is > 0;

    public static RouteValueDictionary ToRoutes<TValue>(IEnumerable<KeyValuePair<string, TValue>> values)
    {
        var routes = new RouteValueDictionary();
        foreach (var (key, value) in values)
        {
            if (value is not null)
            {
                routes[key] = value;
            }
        }
        return routes;
    }

    public static PaginationModel From<T>(
        PagedResult<T> results,
        Func<int, string> pageUrl,
        string? itemLabel = null,
        string? cssClass = null,
        string ariaLabel = "Pagination")
    {
        var hasPageSize = results.PageSize > 0 && results.Items.Count > 0;
        return new PaginationModel
        {
            PageNumber = results.PageNumber,
            TotalPages = results.TotalPages,
            PageUrl = pageUrl,
            FirstItem = hasPageSize ? results.FirstItem : null,
            LastItem = hasPageSize ? results.LastItem : null,
            TotalCount = results.TotalCount > 0 ? results.TotalCount : null,
            ItemLabel = itemLabel,
            CssClass = cssClass,
            AriaLabel = ariaLabel,
        };
    }
}
