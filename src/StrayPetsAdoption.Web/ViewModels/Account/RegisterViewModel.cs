using System.ComponentModel.DataAnnotations;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Accounts;
using StrayPetsAdoption.Web.Validation;

namespace StrayPetsAdoption.Web.ViewModels.Account;

public class RegisterViewModel : IValidatableObject
{
    // The name as on the valid ID, so administrators can match the two.
    [Required(ErrorMessage = "Enter your name."), StringLength(PersonName.MaxGivenName), Display(Name = "Name")]
    public string GivenName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your surname."), StringLength(PersonName.MaxSurname), Display(Name = "Surname")]
    public string Surname { get; set; } = string.Empty;

    [StringLength(PersonName.MaxSuffix), Display(Name = "Suffix (optional)")]
    public string? Suffix { get; set; }

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = PhilippineMobileNumber.RequiredMessage)]
    [StringLength(PhilippineMobileNumber.Length, MinimumLength = PhilippineMobileNumber.Length, ErrorMessage = PhilippineMobileNumber.InvalidMessage)]
    [RegularExpression(PhilippineMobileNumber.Pattern, ErrorMessage = PhilippineMobileNumber.InvalidMessage)]
    [Display(Name = "Telephone number")]
    public string PhoneNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = AgeRequirement.RequiredMessage)]
    [DataType(DataType.Date)]
    [Display(Name = "Date of birth")]
    public DateOnly? DateOfBirth { get; set; }

    [Required, StringLength(100, MinimumLength = 8), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Display(Name = "Confirm password")]
    [Compare(nameof(Password), ErrorMessage = "The passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose an account type."), EnumDataType(typeof(UserRole)), Display(Name = "I am registering as")]
    public UserRole? Role { get; set; }

    [Required(ErrorMessage = "Upload a valid government ID."), Display(Name = "Valid government ID")]
    public IFormFile? ValidId { get; set; }

    /// <summary>A photo of the member holding the same ID beside their face, so administrators can match the two.</summary>
    [Required(ErrorMessage = AccountService.IdSelfieRequiredMessage), Display(Name = "Photo of you holding your ID")]
    [VerificationUpload(VerificationDocumentType.IdSelfie)]
    public IFormFile? IdSelfie { get; set; }

    [StringLength(150), Display(Name = "Shelter name")]
    public string? ShelterName { get; set; }

    [Display(Name = "Shelter certificate")]
    public IFormFile? ShelterCertificate { get; set; }

    [MustBeTrue(ErrorMessage = AccountService.TermsRequiredMessage)]
    [Display(Name = "I agree to the Terms of Service and Privacy Policy")]
    public bool AcceptTerms { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (DateOfBirth is { } dob && !AgeRequirement.IsEligible(dob, DateOnly.FromDateTime(DateTime.UtcNow), out var ageError))
        {
            yield return new ValidationResult(ageError!, [nameof(DateOfBirth)]);
        }

        if (!string.IsNullOrWhiteSpace(Suffix) && PersonName.NormalizeSuffix(Suffix) is null)
        {
            yield return new ValidationResult(
                $"Choose a suffix from the list ({string.Join(", ", PersonName.Suffixes)}), or leave it blank.", [nameof(Suffix)]);
        }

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
        new(GivenName, Surname, Suffix, Email, PhoneNumber, Password, Role!.Value, ValidId!, ShelterName, ShelterCertificate, AcceptTerms, DateOfBirth, IdSelfie);
}
