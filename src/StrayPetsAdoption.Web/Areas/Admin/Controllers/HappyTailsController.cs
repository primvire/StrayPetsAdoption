using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Areas.Admin.ViewModels;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.HappyTails;

namespace StrayPetsAdoption.Web.Areas.Admin.Controllers;

/// <summary>Happy Tail moderation: approve, hide with feedback, and choose the Story of the Week.</summary>
public class HappyTailsController(IHappyTailService stories) : AdminController
{
    [HttpGet("/admin/happy-tails")]
    public async Task<IActionResult> Index(HappyTailStatus status = HappyTailStatus.PendingReview, int pageNumber = 1)
    {
        if (!Enum.IsDefined(status))
        {
            status = HappyTailStatus.PendingReview;
        }

        return View(new HappyTailQueueViewModel(status, await stories.QueueAsync(status, pageNumber), await stories.CountsAsync()));
    }

    [HttpPost("/admin/happy-tails/approve/{id:int}")]
    public async Task<IActionResult> Approve(int id, ReviewForm form, HappyTailStatus status) => ModelState.IsValid
        ? Finish(await stories.ApproveAsync(id, AdminId, form.Note, form.Version), "Story published. The adopter was emailed.", nameof(Index), new { status })
        : RedirectWithMessage(ReviewForm.NoteTooLong, nameof(Index), new { status });

    [HttpPost("/admin/happy-tails/hide/{id:int}")]
    public async Task<IActionResult> Hide(int id, ReviewForm form, HappyTailStatus status) => ModelState.IsValid
        ? Finish(await stories.HideAsync(id, AdminId, form.Note, form.Version), "Story hidden. The adopter was emailed to revise it.", nameof(Index), new { status })
        : RedirectWithMessage(ReviewForm.NoteTooLong, nameof(Index), new { status });

    [HttpPost("/admin/happy-tails/feature/{id:int}")]
    public async Task<IActionResult> Feature(int id) =>
        Finish(await stories.FeatureAsync(id, AdminId), "This is now the Story of the Week.", nameof(Index), new { status = HappyTailStatus.Published });

    [HttpPost("/admin/happy-tails/unfeature/{id:int}")]
    public async Task<IActionResult> Unfeature(int id) =>
        Finish(await stories.UnfeatureAsync(id, AdminId), "No story is featured now.", nameof(Index), new { status = HappyTailStatus.Published });

    public class ReviewForm
    {
        public const string NoteTooLong = "The note can have at most 500 characters.";

        [StringLength(HappyTailStory.MaxNoteLength, ErrorMessage = NoteTooLong)]
        public string? Note { get; set; }

        /// <summary>The story's RowVersion as the administrator saw it, base64.</summary>
        [Required]
        public string RowVersion { get; set; } = string.Empty;

        public byte[] Version
        {
            get
            {
                try
                {
                    return Convert.FromBase64String(RowVersion);
                }
                catch (FormatException)
                {
                    return [];
                }
            }
        }
    }
}
