using System.ComponentModel.DataAnnotations;

namespace StrayPetsAdoption.Web.ViewModels.Password;

public class VerifyResetCodeViewModel
{
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required, RegularExpression("^[0-9]{6}$", ErrorMessage = "Enter the 6-digit code.")]
    [Display(Name = "Reset code")]
    public string Code { get; set; } = string.Empty;
}
