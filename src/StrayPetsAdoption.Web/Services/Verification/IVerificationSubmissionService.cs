using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Services.Verification;

/// <summary>What members may do about their own verification.</summary>
public interface IVerificationSubmissionService
{
    Task<ApplicationUser?> FindAsync(string userId);

    /// <summary>Submits an ID when none was uploaded yet or the last one was rejected.</summary>
    Task<SubmissionResult> SubmitValidIdAsync(string userId, IFormFile file);

    /// <summary>Submits a shelter upgrade, or a new certificate after a rejection.</summary>
    Task<SubmissionResult> SubmitShelterAsync(string userId, string shelterName, IFormFile file);
}
