using System.ComponentModel.DataAnnotations;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Accounts;
using StrayPetsAdoption.Web.Validation;

namespace StrayPetsAdoption.Web.ViewModels.Account;

public class RegisterViewModel : IValidatableObject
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

    [Required(ErrorMessage = "Upload a valid government ID."), Display(Name = "Valid government ID")]
    public IFormFile? ValidId { get; set; }

    [StringLength(150), Display(Name = "Shelter name")]
    public string? ShelterName { get; set; }

    [Display(Name = "Shelter certificate")]
    public IFormFile? ShelterCertificate { get; set; }

    [MustBeTrue(ErrorMessage = AccountService.TermsRequiredMessage)]
    [Display(Name = "I agree to the Terms of Service and Privacy Policy")]
    public bool AcceptTerms { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Role != UserRole.Shelter)
        {
            yield break;
        }

        if (string.IsNullOrWhiteSpace(ShelterName))
        {
            yield return new ValidationResult("Enter the shelter name.", [nameof(ShelterName)]);
        }

        if (ShelterCertificate is null)
        {
            yield return new ValidationResult("Upload the shelter certificate.", [nameof(ShelterCertificate)]);
        }
    }

    /// <summary>Call only when model validation has passed.</summary>
    public RegistrationRequest ToRequest() =>
        new(FullName, Email, Password, Role!.Value, ValidId!, ShelterName, ShelterCertificate, AcceptTerms);
}
