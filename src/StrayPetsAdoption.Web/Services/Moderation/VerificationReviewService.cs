using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Documents;
using StrayPetsAdoption.Web.Services.Notifications;

namespace StrayPetsAdoption.Web.Services.Moderation;

public class VerificationReviewService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    IVerificationDocumentStorage documents,
    IAdoptionNotifier notifier,
    TimeProvider timeProvider) : IVerificationReviewService
{
    public async Task<IReadOnlyList<ApplicationUser>> ListPendingAsync() => await db.Users
        .AsNoTracking()
        .Where(u => u.EmailConfirmed && u.Role != null)
        .Where(u => (u.IdVerificationStatus == IdVerificationStatus.Pending && u.ValidIdFileName != null)
            || u.ShelterVerificationStatus == ShelterVerificationStatus.Pending)
        .OrderBy(u => u.CreatedAt)
        .ToListAsync();

    public Task<ApplicationUser?> FindAsync(string userId) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId && u.Role != null);

    public async Task<StoredDocument?> OpenDocumentAsync(string userId, VerificationDocumentType type) =>
        await FindAsync(userId) is { } user && user.FileNameOf(type) is { } fileName
            ? documents.Open(fileName)
            : null;

    public async Task<ModerationResult> ReviewAsync(
        string userId, VerificationDocumentType type, string fileName, string adminId, string? rejectionReason)
    {
        // The photo holding the ID has no decision of its own: it is decided with the ID.
        if (type == VerificationDocumentType.IdSelfie)
        {
            return ModerationResult.NotAllowed;
        }

        var user = await userManager.FindByIdAsync(userId);
        if (user?.Role is null)
        {
            return ModerationResult.NotFound;
        }

        // Guards against approving a document that was replaced after the page was opened.
        if (user.FileNameOf(type) != fileName)
        {
            return ModerationResult.Conflict;
        }

        var now = timeProvider.GetUtcNow();
        var decided = type == VerificationDocumentType.ValidId
            ? user.TryReviewValidId(adminId, rejectionReason, now)
            : user.TryReviewShelter(adminId, rejectionReason, now);
        if (!decided)
        {
            return ModerationResult.NotAllowed;
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        db.ModerationLogs.Add(new ModerationLog
        {
            AdminId = adminId,
            Action = ActionFor(type, approved: rejectionReason is null),
            TargetUserId = user.Id,
            Reason = rejectionReason ?? "Document approved.",
        });
        if (!(await userManager.UpdateAsync(user)).Succeeded)
        {
            return ModerationResult.Conflict;
        }

        // Promotion: the Identity role follows the account type.
        if (user.Role == UserRole.Shelter && await userManager.IsInRoleAsync(user, AppRoles.Rescuer))
        {
            var changed = await userManager.RemoveFromRoleAsync(user, AppRoles.Rescuer);
            changed = changed.Succeeded ? await userManager.AddToRoleAsync(user, AppRoles.Shelter) : changed;
            if (!changed.Succeeded)
            {
                return ModerationResult.Conflict;
            }
        }

        await transaction.CommitAsync();
        await notifier.VerificationReviewedAsync(user.Id, type, approved: rejectionReason is null, rejectionReason);
        return ModerationResult.Success;
    }

    private static ModerationAction ActionFor(VerificationDocumentType type, bool approved) => (type, approved) switch
    {
        (VerificationDocumentType.ValidId, true) => ModerationAction.ValidIdApproved,
        (VerificationDocumentType.ValidId, false) => ModerationAction.ValidIdRejected,
        (_, true) => ModerationAction.ShelterApproved,
        _ => ModerationAction.ShelterRejected,
    };
}
