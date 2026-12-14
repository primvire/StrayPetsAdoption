using System.ComponentModel.DataAnnotations;

namespace StrayPetsAdoption.Web.ViewModels.Profile;

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Enter your current password."), DataType(DataType.Password), Display(Name = "Current password")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter a new password."), StringLength(100, MinimumLength = 8, ErrorMessage = "Your password must have at least 8 characters.")]
    [DataType(DataType.Password), Display(Name = "New password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Confirm your new password."), DataType(DataType.Password), Display(Name = "Confirm new password")]
    [Compare(nameof(NewPassword), ErrorMessage = "The passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class ChangeEmailViewModel
{
    public string CurrentEmail { get; set; } = string.Empty;

    public string? PendingEmail { get; set; }

    [Required(ErrorMessage = "Enter the new email address."), EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(256), Display(Name = "New email address")]
    public string NewEmail { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your current password."), DataType(DataType.Password), Display(Name = "Current password")]
    public string CurrentPassword { get; set; } = string.Empty;
}

public class VerifyEmailChangeViewModel
{
    public string PendingEmail { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter the 6-digit code."), RegularExpression("^[0-9]{6}$", ErrorMessage = "Enter the 6-digit code.")]
    [Display(Name = "6-digit verification code")]
    public string Code { get; set; } = string.Empty;
}

public class DeleteAccountViewModel
{
    [Required(ErrorMessage = "Enter your current password."), DataType(DataType.Password), Display(Name = "Current password")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Type DELETE to confirm."), Display(Name = "Type DELETE to confirm")]
    public string ConfirmationText { get; set; } = string.Empty;
}
