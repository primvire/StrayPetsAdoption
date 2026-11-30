using System.ComponentModel.DataAnnotations;

namespace StrayPetsAdoption.Web.ViewModels.Password;

public class ForgotPasswordViewModel
{
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;
}
