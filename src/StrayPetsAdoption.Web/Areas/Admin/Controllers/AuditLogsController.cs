using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Areas.Admin.ViewModels;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Moderation;

namespace StrayPetsAdoption.Web.Areas.Admin.Controllers;

/// <summary>Read-only: every moderation action recorded across users and listings.</summary>
public class AuditLogsController(IModerationHistory history) : AdminController
{
    /// <param name="type">The action to show. Not named "action", which MVC reserves for the action's own name.</param>
    /// <param name="page">The page; out of range shows the first or last.</param>
    /// <param name="pageSize">Rows a page; capped at 100 by <see cref="AuditLogQuery"/>.</param>
    /// <param name="pageNumber">The old name for <paramref name="page"/>, so bookmarked links still work.</param>
    [HttpGet]
    public async Task<IActionResult> Index(ModerationAction? type, string? search, int? page, int? pageSize, int? pageNumber)
    {
        var query = AuditLogQuery.Create(type, search, page ?? pageNumber, pageSize);
        return View(new AuditLogViewModel(await history.SearchAsync(query), query));
    }
}
