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
    public async Task<IActionResult> Index(string? search, bool removedOnly, int pageNumber = 1) => View(
        new AdminListViewModel<Pet>(await listings.SearchAsync(search, removedOnly, pageNumber), search, removedOnly));

    /// <summary>Listings sent for review, oldest first, to approve or reject.</summary>
    [HttpGet]
    public async Task<IActionResult> Review(int pageNumber = 1) => View(await listings.ReviewQueueAsync(pageNumber));

    /// <param name="returnTo">"Edit" to go back to the listing's Inspect page rather than the review queue.</param>
    [HttpPost]
    public async Task<IActionResult> Approve(int id, string? returnTo = null) => Finish(
        await listings.ApproveAsync(id, AdminId),
        "Listing approved and posted publicly.",
        returnTo == nameof(Edit) ? nameof(Edit) : nameof(Review),
        returnTo == nameof(Edit) ? new { id } : null);

    [HttpPost]
    public async Task<IActionResult> Reject(int id, OptionalReasonForm form, string? returnTo = null)
    {
        var (action, route) = returnTo == nameof(Edit) ? (nameof(Edit), (object?)new { id }) : (nameof(Review), null);
        return ModelState.IsValid
            ? Finish(await listings.RejectAsync(id, AdminId, form.Reason), "Listing rejected. It stays off public pages.", action, route)
            : RedirectWithMessage("Enter a reason of up to 500 characters, or leave it empty.", action, route);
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
        model.ValidateListing(ModelState, isDraft: false);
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
