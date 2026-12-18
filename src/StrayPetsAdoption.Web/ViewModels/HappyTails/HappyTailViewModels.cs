using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.HappyTails;

namespace StrayPetsAdoption.Web.ViewModels.HappyTails;

public record HappyTailGalleryViewModel(HappyTailGallery Gallery, HappyTailSearch Search, DateOnly Today)
{
    public Dictionary<string, string?> RouteFor(int pageNumber) => new()
    {
        ["search"] = Search.Search,
        ["province"] = Search.Province,
        ["city"] = Search.City,
        ["pageNumber"] = pageNumber.ToString(),
    };
}

/// <param name="ShareUrl">The story's absolute address, for Open Graph and "Copy story link".</param>
/// <param name="ImageUrl">Absolute, for og:image; the "after" photo, or the listing photo without one.</param>
public record HappyTailDetailsViewModel(HappyTailCard Story, DateOnly Today, string ShareUrl, string? ImageUrl)
{
    /// <summary>The start of the story on one line, for og:description.</summary>
    public string Summary
    {
        get
        {
            var text = string.Join(' ', Story.StoryBody.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            return text.Length <= 200 ? text : text[..197].TrimEnd() + "...";
        }
    }
}

/// <summary>The adopter's share or edit form.</summary>
public class HappyTailFormViewModel
{
    [Required(ErrorMessage = "Give your story a title."), StringLength(HappyTailStory.MaxTitleLength, MinimumLength = 3)]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tell your story."), Display(Name = "Your story")]
    [StringLength(HappyTailStory.MaxBodyLength, MinimumLength = HappyTailStory.MinBodyLength,
        ErrorMessage = "Tell the story in {2} to {1} characters.")]
    public string StoryBody { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter the day your pet came home."), Display(Name = "Day your pet came home")]
    public DateOnly? AdoptedDate { get; set; }

    [Display(Name = "\"After\" photo")]
    public IFormFile? Photo { get; set; }

    // ---- Display only; set by the controller.

    [ValidateNever]
    public string PetName { get; set; } = string.Empty;

    [ValidateNever]
    public string? BeforePhotoUrl { get; set; }

    [ValidateNever]
    public string? CurrentPhotoUrl { get; set; }

    [ValidateNever]
    public HappyTailStatus? Status { get; set; }

    [ValidateNever]
    public string? ModerationNote { get; set; }

    [ValidateNever]
    public DateOnly EarliestDate { get; set; }

    [ValidateNever]
    public DateOnly Today { get; set; }

    public bool IsEdit => Status is not null;

    public static HappyTailFormViewModel For(HappyTailDraft draft, DateOnly today)
    {
        var story = draft.Story;
        var model = new HappyTailFormViewModel
        {
            Title = story?.Title ?? string.Empty,
            StoryBody = story?.StoryBody ?? string.Empty,
            AdoptedDate = story?.AdoptedDate ?? draft.ApprovedDate,
        };
        model.ShowDisplayValues(draft, today);
        return model;
    }

    public void ShowDisplayValues(HappyTailDraft draft, DateOnly today)
    {
        PetName = draft.Pet.Name;
        BeforePhotoUrl = draft.Pet.PhotoUrl;
        CurrentPhotoUrl = draft.Story?.AfterPhotoUrl;
        Status = draft.Story?.Status;
        ModerationNote = draft.Story?.ModerationNote;
        EarliestDate = draft.EarliestDate;
        Today = today;
    }
}

/// <summary>Labels and colours of a story's status, for adopters and administrators.</summary>
public static class HappyTailDisplay
{
    public static string Label(HappyTailStatus status) => status switch
    {
        HappyTailStatus.Published => "Published",
        HappyTailStatus.Hidden => "Needs revision",
        _ => "Pending review",
    };

    public static string BadgeClass(HappyTailStatus status) => status switch
    {
        HappyTailStatus.Published => "ht-badge ht-badge--published",
        HappyTailStatus.Hidden => "ht-badge ht-badge--hidden",
        _ => "ht-badge ht-badge--pending",
    };
}
