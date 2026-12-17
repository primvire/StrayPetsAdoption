using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Moderation;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Areas.Admin.ViewModels;

public record AdminListViewModel<T>(PagedResult<T> Results, string? Search, bool Flagged);

public record AdminListingsViewModel(
    PagedResult<Pet> Results,
    string? Search,
    AdminListingFilter Filter,
    int PendingApprovalCount);
