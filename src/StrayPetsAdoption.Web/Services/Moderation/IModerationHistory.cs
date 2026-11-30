using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Services.Moderation;

public interface IModerationHistory
{
    Task<IReadOnlyList<ModerationLog>> ForUserAsync(string userId);

    Task<IReadOnlyList<ModerationLog>> ForPetAsync(int petId);
}
