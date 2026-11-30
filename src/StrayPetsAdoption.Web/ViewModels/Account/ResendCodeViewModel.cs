using System.ComponentModel.DataAnnotations;

namespace StrayPetsAdoption.Web.ViewModels.Account;

public class ResendCodeViewModel
{
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;
}
