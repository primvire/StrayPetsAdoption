using System.ComponentModel.DataAnnotations;

namespace StrayPetsAdoption.Web.Areas.Admin.ViewModels;

public class ReasonForm
{
    [Required, StringLength(500)]
    public string Reason { get; set; } = string.Empty;
}
