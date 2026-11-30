using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Services.Applications;

/// <summary>What a rescuer may do with applications for their own pets.</summary>
public interface IApplicationReviewService
{
    /// <summary>Loads the pet with its applications and applicants; null when it is not the rescuer's pet.</summary>
    Task<Pet?> FindPetWithApplicationsAsync(int petId, string rescuerId);

    /// <summary>Approves one application, marks the pet adopted and rejects the competing pending ones.
    /// Refused while the adopter is suspended.</summary>
    Task<ApplicationChangeResult> ApproveAsync(int applicationId, string rescuerId);

    Task<ApplicationChangeResult> RejectAsync(int applicationId, string rescuerId);
}
