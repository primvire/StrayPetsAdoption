using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Services.Applications;

namespace StrayPetsAdoption.Web.Controllers;

/// <summary>Reviewing applications for the signed-in rescuer's own pets.</summary>
[Authorize(Roles = AppRoles.PetManagers)]
public class ApplicationReviewsController(IApplicationReviewService reviews) : Controller
{
    private string RescuerId => User.GetUserId()!;

    [HttpGet]
    public async Task<IActionResult> Index(int petId)
    {
        var pet = await reviews.FindPetWithApplicationsAsync(petId, RescuerId);
        return pet is null ? NotFound() : View(pet);
    }

    [HttpPost]
    public async Task<IActionResult> Approve(int id, int petId) => Finish(
        await reviews.ApproveAsync(id, RescuerId), petId, "Application approved. The pet is now adopted.");

    [HttpPost]
    public async Task<IActionResult> Reject(int id, int petId) => Finish(
        await reviews.RejectAsync(id, RescuerId), petId, "Application rejected.");

    private IActionResult Finish(ApplicationChangeResult result, int petId, string successMessage)
    {
        if (result == ApplicationChangeResult.NotFound)
        {
            return NotFound();
        }

        TempData[TempDataKeys.StatusMessage] = result switch
        {
            ApplicationChangeResult.Success => successMessage,
            ApplicationChangeResult.PetUnavailable => "Applications for a removed listing cannot be approved.",
            ApplicationChangeResult.AdopterSuspended =>
                "This applicant's account is suspended, so the application cannot be approved. You can still reject it.",
            _ => "This application is no longer pending.",
        };
        return RedirectToAction(nameof(Index), new { petId });
    }
}
