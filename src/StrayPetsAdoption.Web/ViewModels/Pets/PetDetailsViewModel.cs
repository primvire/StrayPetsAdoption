using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.ViewModels.Pets;

/// <param name="SaveCount">How many active members saved the pet; shown when at least 1.</param>
public record PetDetailsViewModel(
    Pet Pet,
    bool IsOwner,
    bool CanApply,
    SavedPets.HeartContext Hearts,
    int SaveCount = 0,
    IReadOnlyList<PetQuestion>? Questions = null,
    ApplicationUser? Viewer = null);
