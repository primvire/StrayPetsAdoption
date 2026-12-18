using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Areas.Admin.ViewModels;

public record AdminListViewModel<T>(PagedResult<T> Results, string? Search, bool Flagged);
