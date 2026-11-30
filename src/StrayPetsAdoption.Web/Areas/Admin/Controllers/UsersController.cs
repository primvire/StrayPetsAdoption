using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Areas.Admin.ViewModels;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Moderation;

namespace StrayPetsAdoption.Web.Areas.Admin.Controllers;

/// <summary>FR-ADM-01: account suspension.</summary>
public class UsersController(IUserModerationService users, IModerationHistory history) : AdminController
{
    private const string ReasonRequired = "Enter a reason of up to 500 characters.";

    [HttpGet]
    public async Task<IActionResult> Index(string? search, bool suspendedOnly, int pageNumber = 1) => View(
        new AdminListViewModel<ApplicationUser>(
            await users.SearchAsync(search, suspendedOnly, pageNumber), search, suspendedOnly));

    [HttpGet]
    public async Task<IActionResult> Details(string id)
    {
        var user = await users.FindAsync(id);
        return user is null
            ? NotFound()
            : View(new UserDetailsViewModel(user, await history.ForUserAsync(id)));
    }

    [HttpPost]
    public async Task<IActionResult> Suspend(string id, ReasonForm form) => ModelState.IsValid
        ? Finish(
            await users.SuspendAsync(id, AdminId, form.Reason.Trim()), "Account suspended.", nameof(Details), new { id })
        : RedirectWithMessage(ReasonRequired, nameof(Details), new { id });

    [HttpPost]
    public async Task<IActionResult> Reinstate(string id, ReasonForm form) => ModelState.IsValid
        ? Finish(
            await users.ReinstateAsync(id, AdminId, form.Reason.Trim()), "Account reinstated.", nameof(Details), new { id })
        : RedirectWithMessage(ReasonRequired, nameof(Details), new { id });
}
