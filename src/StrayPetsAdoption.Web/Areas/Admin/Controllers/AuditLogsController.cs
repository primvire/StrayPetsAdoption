using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Areas.Admin.ViewModels;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Moderation;

namespace StrayPetsAdoption.Web.Areas.Admin.Controllers;

/// <summary>Read-only: every moderation action recorded across users and listings.</summary>
public class AuditLogsController(IModerationHistory history) : AdminController
{
    /// <param name="type">The action to show. Not named "action", which MVC reserves for the action's own name.</param>
    [HttpGet]
    public async Task<IActionResult> Index(ModerationAction? type, string? search, int pageNumber = 1)
    {
        var chosen = type is { } a && Enum.IsDefined(a) ? a : (ModerationAction?)null;
        var text = string.IsNullOrWhiteSpace(search) ? null : search.Trim()[..Math.Min(search.Trim().Length, 100)];
        return View(new AuditLogViewModel(await history.SearchAsync(chosen, text, pageNumber), chosen, text));
    }
}
