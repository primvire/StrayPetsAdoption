using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.ViewModels.Profile;

public record ProfileViewModel(ApplicationUser User, ShelterFormViewModel Shelter);
