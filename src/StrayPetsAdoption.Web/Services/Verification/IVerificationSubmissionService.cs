using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Documents;

namespace StrayPetsAdoption.Web.Services.Verification;

/// <summary>What members may do about their own verification.</summary>
public interface IVerificationSubmissionService
{
    Task<ApplicationUser?> FindAsync(string userId);

    /// <summary>
    /// Submits an ID, with a photo of the member holding it, when none was uploaded yet or the last one was
    /// rejected. Both replace any earlier files.
    /// </summary>
    Task<SubmissionResult> SubmitValidIdAsync(string userId, IFormFile file, IFormFile selfie);

    /// <summary>
    /// One of the member's own stored documents, decrypted, or null when there is none. Only ever looked up by the
    /// signed-in member's id, so no member can open another's.
    /// </summary>
    Task<StoredDocument?> OpenOwnDocumentAsync(string userId, VerificationDocumentType type);

    /// <summary>Submits a shelter upgrade, or a new certificate after a rejection.</summary>
    Task<SubmissionResult> SubmitShelterAsync(string userId, string shelterName, IFormFile file);
}
