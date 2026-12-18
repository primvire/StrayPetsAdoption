using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Areas.Admin.ViewModels;

public record AccountReportsViewModel(
    AccountReportStatus? Status,
    PagedResult<AccountReport> Results);
