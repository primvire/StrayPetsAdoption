using System.ComponentModel.DataAnnotations;

namespace StrayPetsAdoption.Web.ViewModels.Account;

public class VerifyEmailViewModel
{
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required, RegularExpression("^[0-9]{6}$", ErrorMessage = "Enter the 6-digit code.")]
    [Display(Name = "Verification code")]
    public string Code { get; set; } = string.Empty;
}
