using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Controllers;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Services.SavedPets;

namespace StrayPetsAdoption.Web.ViewComponents;

/// <summary>The navbar's Saved link with the member's count, which saved-pets.js keeps current. Not for administrators.</summary>
public class SavedLinkViewComponent(ISavedPetService saved) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        if (UserClaimsPrincipal.Identity?.IsAuthenticated != true || UserClaimsPrincipal.IsInRole(AppRoles.Admin))
        {
            return Content(string.Empty);
        }

        return View(await saved.CountAsync(UserClaimsPrincipal.GetUserId()!));
    }
}
