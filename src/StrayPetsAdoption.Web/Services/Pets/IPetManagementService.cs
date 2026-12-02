using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Services.Pets;

/// <summary>Listing management. Every operation is limited to pets owned by the given rescuer.</summary>
public interface IPetManagementService
{
    Task<IReadOnlyList<Pet>> ListAsync(string rescuerId);

    /// <summary>Returns null when the pet does not exist, is archived or belongs to someone else.</summary>
    Task<Pet?> FindEditableAsync(int petId, string rescuerId);

    /// <summary>Only verified accounts may create or edit listings.</summary>
    Task<bool> CanPublishAsync(string rescuerId);

    Task<PetSaveResult> CreateAsync(string rescuerId, PetDetails details, IFormFile photo);

    /// <summary>
    /// Keeps the current photo when <paramref name="photo"/> is null. Fails with a conflict when the listing changed
    /// after <paramref name="rowVersion"/> was read.
    /// </summary>
    Task<PetSaveResult> UpdateAsync(int petId, string rescuerId, PetDetails details, IFormFile? photo, byte[] rowVersion);

    Task<PetDeleteResult> DeleteAsync(int petId, string rescuerId);
}
