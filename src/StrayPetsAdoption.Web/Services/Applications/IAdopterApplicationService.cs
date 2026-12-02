using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Services.Applications;

/// <summary>What an adopter may do with their own applications.</summary>
public interface IAdopterApplicationService
{
    /// <summary>Contact number and address from the adopter's profile, or else from their latest application.</summary>
    Task<ApplicationPrefill> GetPrefillAsync(string adopterId);

    /// <summary>Reports whether <see cref="ApplyAsync"/> would currently succeed.</summary>
    Task<ApplyResult> CheckAsync(int petId, string adopterId);

    Task<ApplyResult> ApplyAsync(int petId, string adopterId, ApplicationDetails details);

    Task<ApplicationChangeResult> WithdrawAsync(int applicationId, string adopterId);

    Task<IReadOnlyList<AdoptionApplication>> ListAsync(string adopterId);
}
