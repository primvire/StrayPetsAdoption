using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Areas.Admin.ViewModels;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Chat;
using StrayPetsAdoption.Web.Services.Moderation;

namespace StrayPetsAdoption.Web.Areas.Admin.Controllers;

/// <summary>FR-ADM-02: listing moderation.</summary>
public class ListingsController(IListingModerationService listings, IModerationHistory history, IChatService chat) : AdminController
{
    private const string ReasonRequired = "Enter a reason of up to 500 characters.";

    [HttpGet]
    public async Task<IActionResult> Index(string? search, bool removedOnly = false, AdminListingFilter? filter = null, int pageNumber = 1)
    {
        var activeFilter = filter is { } chosen && Enum.IsDefined(chosen)
            ? chosen
            : removedOnly ? AdminListingFilter.Removed : AdminListingFilter.All;
        var results = await listings.SearchAsync(search, activeFilter, pageNumber);
        var pendingCount = await listings.CountPendingApprovalAsync();
        return View(new AdminListingsViewModel(results, search, activeFilter, pendingCount));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var pet = await listings.FindAsync(id);
        if (pet is null)
        {
            return NotFound();
        }

        var model = new ListingEditViewModel { ModerationNote = pet.ModerationNote };
        model.CopyFrom(pet);
        return await EditViewAsync(model, pet);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, ListingEditViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var pet = await listings.FindAsync(id);
            return pet is null ? NotFound() : await EditViewAsync(model, pet);
        }

        return Finish(
            await listings.EditAsync(id, AdminId, model.ToEdit(), model.Reason.Trim()),
            "Listing updated.",
            nameof(Edit),
            new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Approve(int id, string? reason = null) =>
        Finish(await listings.ApproveAsync(id, AdminId, reason), "Listing approved and now publicly visible.", nameof(Edit), new { id });

    [HttpPost]
    public async Task<IActionResult> Reject(int id, ReasonForm form) => ModelState.IsValid && !string.IsNullOrWhiteSpace(form.Reason)
        ? Finish(await listings.RejectAsync(id, AdminId, form.Reason.Trim()), "Listing rejected. Feedback was emailed to the owner.", nameof(Edit), new { id })
        : RedirectWithMessage("Enter feedback of up to 500 characters.", nameof(Edit), new { id });

    [HttpPost]
    public async Task<IActionResult> Remove(int id, ReasonForm form) => ModelState.IsValid
        ? Finish(
            await listings.RemoveAsync(id, AdminId, form.Reason.Trim()), "Listing removed from public view.", nameof(Edit), new { id })
        : RedirectWithMessage(ReasonRequired, nameof(Edit), new { id });

    [HttpPost]
    public async Task<IActionResult> Restore(int id, ReasonForm form) => ModelState.IsValid
        ? Finish(
            await listings.RestoreAsync(id, AdminId, form.Reason.Trim()), "Listing restored.", nameof(Edit), new { id })
        : RedirectWithMessage(ReasonRequired, nameof(Edit), new { id });

    private async Task<IActionResult> EditViewAsync(ListingEditViewModel model, Pet pet)
    {
        model.Pet = pet;
        model.History = await history.ForPetAsync(pet.Id);
        model.ConversationId = await chat.FindConversationIdForPetAsync(pet.Id);
        return View(nameof(Edit), model);
    }
}
