using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Controllers;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Services.Moderation;

namespace StrayPetsAdoption.Web.Areas.Admin.Controllers;

/// <summary>Base of every admin controller: access control and shared result handling live here.</summary>
[Area("Admin")]
[Authorize(Roles = AppRoles.Admin)]
public abstract class AdminController : Controller
{
    protected string AdminId => User.GetUserId()!;

    /// <summary>Turns a moderation result into a message and a redirect.</summary>
    protected IActionResult Finish(ModerationResult result, string successMessage, string action, object? routeValues)
    {
        if (result == ModerationResult.NotFound)
        {
            return NotFound();
        }

        return RedirectWithMessage(
            result switch
            {
                ModerationResult.Success => successMessage,
                ModerationResult.Conflict => "This item changed since you opened it. Review it again.",
                ModerationResult.InvalidLocation => Services.Pets.PetLocation.Required,
                _ => "This action is not allowed for the item's current state.",
            },
            action,
            routeValues);
    }

    protected IActionResult RedirectWithMessage(string message, string action, object? routeValues)
    {
        TempData[TempDataKeys.StatusMessage] = message;
        return RedirectToAction(action, routeValues);
    }
}
