using System.ComponentModel.DataAnnotations;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.ViewModels.Profile;

public class AccountReportFormViewModel
{
    [Required(ErrorMessage = "Choose a reason for your report.")]
    [EnumDataType(typeof(AccountReportReason), ErrorMessage = "Choose a valid reason for your report.")]
    [Display(Name = "Reason")]
    public AccountReportReason? Reason { get; set; }

    [Required(ErrorMessage = "Please describe what happened.")]
    [StringLength(
        AccountReport.MaxDetailsLength,
        MinimumLength = AccountReport.MinDetailsLength,
        ErrorMessage = "Please provide between 10 and 1000 characters explaining the issue.")]
    [Display(Name = "Details")]
    public string Details { get; set; } = string.Empty;
}
