using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Areas.Admin.ViewModels;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Moderation;

namespace StrayPetsAdoption.Web.Areas.Admin.Controllers;

/// <summary>Review queue for valid IDs and shelter certificates.</summary>
public class VerificationsController(
    IVerificationReviewService reviews,
    IModerationHistory history,
    ILogger<VerificationsController> logger) : AdminController
{
    [HttpGet]
    public async Task<IActionResult> Index() => View(await reviews.ListPendingAsync());

    [HttpGet]
    public async Task<IActionResult> Review(string id)
    {
        var user = await reviews.FindAsync(id);
        return user is null
            ? NotFound()
            : View(new UserDetailsViewModel(user, await history.ForUserAsync(id)));
    }

    /// <summary>The only way to read a stored document.</summary>
    [HttpGet]
    public async Task<IActionResult> Document(string id, VerificationDocumentType type, bool download = false)
    {
        if (!ModelState.IsValid || !Enum.IsDefined(type))
        {
            return NotFound();
        }

        var document = await reviews.OpenDocumentAsync(id, type);
        if (document is null)
        {
            return NotFound();
        }

        logger.LogInformation("Admin {AdminId} opened the {Type} of user {UserId}.", AdminId, type, id);
        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";

        var extension = document.ContentType[(document.ContentType.IndexOf('/') + 1)..];
        return download
            ? File(document.Content, document.ContentType, $"{type}.{extension}")
            : File(document.Content, document.ContentType);
    }

    [HttpPost]
    public async Task<IActionResult> Approve(string id, ReviewDecision decision) => ModelState.IsValid
        ? Finish(
            await reviews.ReviewAsync(id, decision.Type!.Value, decision.FileName, AdminId, rejectionReason: null),
            "Document approved.",
            nameof(Review),
            new { id })
        : RedirectWithMessage("The decision was incomplete.", nameof(Review), new { id });

    [HttpPost]
    public async Task<IActionResult> Reject(string id, ReviewDecision decision)
    {
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(decision.Reason))
        {
            return RedirectWithMessage("Enter a rejection reason of up to 500 characters.", nameof(Review), new { id });
        }

        return Finish(
            await reviews.ReviewAsync(
                id, decision.Type!.Value, decision.FileName, AdminId, decision.Reason.Trim()),
            "Document rejected.",
            nameof(Review),
            new { id });
    }
}
