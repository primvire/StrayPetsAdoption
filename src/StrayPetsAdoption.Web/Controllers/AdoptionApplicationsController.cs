using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Controllers;

[Authorize(Roles = AppRoles.Adopter)]
public class AdoptionApplicationsController(IPetCatalogService catalog) : Controller
{
    /// <summary>Entry point of "Apply to Adopt". The application form itself arrives in Step 4.</summary>
    [HttpGet]
    public async Task<IActionResult> Create(int petId)
    {
        if (await catalog.FindAsync(petId, viewerId: null) is null)
        {
            return NotFound();
        }

        TempData[TempDataKeys.StatusMessage] = "Online adoption applications are coming soon.";
        return RedirectToAction(nameof(PetsController.Details), "Pets", new { id = petId });
    }
}
