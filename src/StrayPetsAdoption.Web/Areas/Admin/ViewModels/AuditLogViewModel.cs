using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Moderation;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Areas.Admin.ViewModels;

public record AuditLogViewModel(PagedResult<AuditLogEntry> Results, AuditLogQuery Query)
{
    public ModerationAction? Action => Query.Action;

    public string? Search => Query.Search;

    public int PageSize => Query.Page.Size;

    /// <summary>The page numbers to link, with <c>null</c> for a gap.</summary>
    public IReadOnlyList<int?> PageNumbers => PageWindow.For(Results.PageNumber, Results.TotalPages);

    /// <summary>
    /// Route values for another page with the same filters. The default page size is left out of the link,
    /// and so are empty filters, to keep links short.
    /// </summary>
    public Dictionary<string, string?> RouteFor(int page) => new()
    {
        ["type"] = Action?.ToString(),
        ["search"] = Search,
        ["pageSize"] = PageSize == ModerationHistory.AuditPageSize ? null : PageSize.ToString(),
        ["page"] = page.ToString(),
    };
}
