using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Areas.Admin.ViewModels;

public record UserDetailsViewModel(ApplicationUser User, IReadOnlyList<ModerationLog> History);
