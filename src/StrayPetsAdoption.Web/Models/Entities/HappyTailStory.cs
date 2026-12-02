using System.ComponentModel.DataAnnotations;
using StrayPetsAdoption.Web.Models.Common;

namespace StrayPetsAdoption.Web.Models.Entities;

/// <summary>Where a story is in moderation. Derived from the stored fields, never stored itself.</summary>
public enum HappyTailStatus
{
    /// <summary>New or edited since the last review: waiting for an administrator.</summary>
    PendingReview = 1,

    Published = 2,

    /// <summary>Reviewed and not public; the adopter sees the administrator's note as "Needs revision".</summary>
    Hidden = 3,
}

/// <summary>
/// The adopter's follow-up story about a pet adopted through the site: one per approved adoption, editable at any
/// time. Every edit sends it back to the administrators, so nothing unreviewed is ever public.
/// </summary>
public class HappyTailStory : AuditableEntity
{
    public const int MaxTitleLength = 120;
    public const int MinBodyLength = 50;
    public const int MaxBodyLength = 4000;
    public const int MaxNoteLength = 500;

    private HappyTailStory()
    {
    }

    public int AdoptionApplicationId { get; private set; }

    public AdoptionApplication? Application { get; private set; }

    public int PetId { get; private set; }

    public Pet? Pet { get; private set; }

    /// <summary>Always the adopter of the application.</summary>
    public string SubmittedByUserId { get; private set; } = string.Empty;

    public ApplicationUser? SubmittedBy { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string StoryBody { get; private set; } = string.Empty;

    /// <summary>A server-generated <c>/uploads/stories/...</c> address.</summary>
    public string? AfterPhotoUrl { get; private set; }

    /// <summary>The day the pet went home; "time in forever home" counts from it.</summary>
    public DateOnly AdoptedDate { get; private set; }

    public bool IsApprovedForPublic { get; private set; }

    /// <summary>"Story of the Week". At most one story is featured, and only a published one.</summary>
    public bool IsFeatured { get; private set; }

    /// <summary>The administrator's feedback to the adopter, shown with "Needs revision".</summary>
    public string? ModerationNote { get; private set; }

    /// <summary>Null while waiting for review: when submitted and again after every edit.</summary>
    public DateTimeOffset? ReviewedAt { get; private set; }

    public string? ReviewedByAdminId { get; private set; }

    /// <summary>
    /// Changed by SQL Server on every update. A review carries the version the administrator read, so an edit made
    /// meanwhile is never approved unseen.
    /// </summary>
    [Timestamp]
    public byte[] RowVersion { get; private set; } = [];

    public HappyTailStatus Status => IsApprovedForPublic ? HappyTailStatus.Published
        : ReviewedAt is null ? HappyTailStatus.PendingReview
        : HappyTailStatus.Hidden;

    public static HappyTailStory Submit(AdoptionApplication application, string title, string body, string? afterPhotoUrl, DateOnly adoptedDate)
    {
        var story = new HappyTailStory
        {
            AdoptionApplicationId = application.Id,
            PetId = application.PetId,
            SubmittedByUserId = application.AdopterId,
        };
        story.Edit(title, body, afterPhotoUrl, adoptedDate);
        return story;
    }

    /// <summary>Changes the story and sends it back for review; a published story stops being public until approved.</summary>
    public void Edit(string title, string body, string? afterPhotoUrl, DateOnly adoptedDate)
    {
        Title = title;
        StoryBody = body;
        AfterPhotoUrl = afterPhotoUrl;
        AdoptedDate = adoptedDate;
        IsApprovedForPublic = false;
        IsFeatured = false;
        ModerationNote = null;
        ReviewedAt = null;
        ReviewedByAdminId = null;
    }

    public bool TryApprove(string adminId, string? note, DateTimeOffset now)
    {
        if (IsApprovedForPublic)
        {
            return false;
        }

        IsApprovedForPublic = true;
        Review(adminId, note, now);
        return true;
    }

    /// <summary>Takes a pending or published story out of public view, with optional feedback for the adopter.</summary>
    public bool TryHide(string adminId, string? note, DateTimeOffset now)
    {
        if (Status == HappyTailStatus.Hidden)
        {
            return false;
        }

        IsApprovedForPublic = false;
        IsFeatured = false;
        Review(adminId, note, now);
        return true;
    }

    /// <summary>The caller un-features every other story in the same save.</summary>
    public bool TryFeature()
    {
        if (!IsApprovedForPublic || IsFeatured)
        {
            return false;
        }

        IsFeatured = true;
        return true;
    }

    public bool TryUnfeature()
    {
        if (!IsFeatured)
        {
            return false;
        }

        IsFeatured = false;
        return true;
    }

    private void Review(string adminId, string? note, DateTimeOffset now)
    {
        ModerationNote = note;
        ReviewedAt = now;
        ReviewedByAdminId = adminId;
    }
}
