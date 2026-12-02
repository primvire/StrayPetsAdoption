using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Moderation;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Areas.Admin.ViewModels;

public record AuditLogViewModel(PagedResult<AuditLogEntry> Results, ModerationAction? Action, string? Search)
{
    public Dictionary<string, string?> RouteFor(int pageNumber) => new()
    {
        ["type"] = Action?.ToString(),
        ["search"] = Search,
        ["pageNumber"] = pageNumber.ToString(),
    };
}
