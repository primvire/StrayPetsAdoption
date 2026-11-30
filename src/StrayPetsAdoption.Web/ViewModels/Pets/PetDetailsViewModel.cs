using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.ViewModels.Pets;

public record PetDetailsViewModel(Pet Pet, bool IsOwner, bool CanApply);
