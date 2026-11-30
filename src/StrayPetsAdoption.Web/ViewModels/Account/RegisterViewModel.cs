using System.ComponentModel.DataAnnotations;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.ViewModels.Account;

public class RegisterViewModel
{
    [Required, StringLength(150), Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 8), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Display(Name = "Confirm password")]
    [Compare(nameof(Password), ErrorMessage = "The passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose an account type."), EnumDataType(typeof(UserRole)), Display(Name = "I am registering as")]
    public UserRole? Role { get; set; }
}
