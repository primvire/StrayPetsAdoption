using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.Photos;

namespace StrayPetsAdoption.Web.Services.Chat;

public enum AdoptionUpdateStatus
{
    Posted,
    Invalid,
    NotAllowed,
}

public record AdoptionUpdateResult(AdoptionUpdateStatus Status, string? Error = null)
{
    public static AdoptionUpdateResult Posted { get; } = new(AdoptionUpdateStatus.Posted);

    public static AdoptionUpdateResult NotAllowed { get; } = new(AdoptionUpdateStatus.NotAllowed);

    public static AdoptionUpdateResult Invalid(string error) => new(AdoptionUpdateStatus.Invalid, error);
}

public interface IAdoptionUpdateService
{
    Task<IReadOnlyList<AdoptionUpdateView>?> ListAsync(int conversationId, string viewerId, bool viewerIsAdmin);

    Task<AdoptionUpdateResult> PostAsync(int conversationId, string authorId, AdoptionMilestone milestone, string? note, IFormFile? photo);
}

/// <summary>
/// Post-adoption check-in updates. Enforces the same participant rules, text bounds and private PhotoCategory.Chat
/// upload protections as adoption chat messages.
/// </summary>
public class AdoptionUpdateService(
    ApplicationDbContext db,
    IChatService chat,
    IPhotoStorage photos,
    IAdoptionNotifier notifier,
    TimeProvider clock) : IAdoptionUpdateService
{
    public async Task<IReadOnlyList<AdoptionUpdateView>?> ListAsync(int conversationId, string viewerId, bool viewerIsAdmin)
    {
        if (await chat.OpenAsync(conversationId, viewerId, viewerIsAdmin) is null)
        {
            return null;
        }

        var rows = await db.AdoptionUpdates
            .AsNoTracking()
            .Include(u => u.Author)
            .Where(u => u.ConversationId == conversationId)
            .OrderByDescending(u => u.CreatedAt)
            .ThenByDescending(u => u.Id)
            .ToListAsync();

        return rows.Select(u => new AdoptionUpdateView(
            u.Id,
            u.AuthorId,
            u.Author?.DisplayName ?? "Member",
            u.Author?.VerifiedBadge,
            u.AuthorId == viewerId,
            u.Milestone,
            u.Note,
            u.PhotoUrl,
            u.CreatedAt)).ToList();
    }

    public async Task<AdoptionUpdateResult> PostAsync(int conversationId, string authorId, AdoptionMilestone milestone, string? note, IFormFile? photo)
    {
        var thread = await chat.OpenAsync(conversationId, authorId, viewerIsAdmin: false);
        if (thread is not { CanSend: true })
        {
            return AdoptionUpdateResult.NotAllowed;
        }

        if (!Enum.IsDefined(milestone))
        {
            milestone = AdoptionMilestone.JustSharing;
        }

        var trimmed = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (trimmed is null && photo is null)
        {
            return AdoptionUpdateResult.Invalid("Write an update note or choose a photo.");
        }

        if (trimmed?.Length > AdoptionUpdate.MaxNoteLength)
        {
            return AdoptionUpdateResult.Invalid($"An update can have at most {AdoptionUpdate.MaxNoteLength} characters.");
        }

        string? photoUrl = null;
        if (photo is not null)
        {
            var upload = await photos.SaveAsync(photo, PhotoCategory.Chat);
            if (upload.Error is not null)
            {
                return AdoptionUpdateResult.Invalid(upload.Error);
            }

            photoUrl = upload.Url;
        }

        var update = AdoptionUpdate.Create(conversationId, authorId, milestone, trimmed, photoUrl, clock.GetUtcNow());
        db.AdoptionUpdates.Add(update);
        try
        {
            await db.SaveChangesAsync();
        }
        catch
        {
            if (photoUrl is not null)
            {
                photos.Delete(photoUrl);
            }

            throw;
        }

        await notifier.AdoptionUpdatePostedAsync(update.Id);
        return AdoptionUpdateResult.Posted;
    }
}
