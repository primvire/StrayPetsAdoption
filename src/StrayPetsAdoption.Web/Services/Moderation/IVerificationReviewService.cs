using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Documents;

namespace StrayPetsAdoption.Web.Services.Moderation;

public interface IVerificationReviewService
{
    /// <summary>Accounts with a confirmed email and a document waiting for review, oldest first.</summary>
    Task<IReadOnlyList<ApplicationUser>> ListPendingAsync();

    Task<ApplicationUser?> FindAsync(string userId);

    Task<StoredDocument?> OpenDocumentAsync(string userId, VerificationDocumentType type);

    /// <summary>
    /// Decides on exactly the document the administrator looked at (<paramref name="fileName"/>).
    /// A null <paramref name="rejectionReason"/> approves.
    /// </summary>
    Task<ModerationResult> ReviewAsync(
        string userId, VerificationDocumentType type, string fileName, string adminId, string? rejectionReason);
}
