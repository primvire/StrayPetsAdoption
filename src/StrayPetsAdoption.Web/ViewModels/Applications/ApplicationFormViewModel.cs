using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using StrayPetsAdoption.Web.Services.Applications;

namespace StrayPetsAdoption.Web.ViewModels.Applications;

public class ApplicationFormViewModel
{
    public int PetId { get; set; }

    /// <summary>Display only; set by the controller.</summary>
    [ValidateNever]
    public string PetName { get; set; } = string.Empty;

    [Required, StringLength(2000), Display(Name = "Why do you want to adopt this pet?")]
    public string Reason { get; set; } = string.Empty;

    [Required, StringLength(1000), Display(Name = "Describe your living situation")]
    public string LivingSituation { get; set; } = string.Empty;

    [StringLength(500), Display(Name = "Other pets (optional)")]
    public string? OtherPets { get; set; }

    [Required, StringLength(30), Display(Name = "Contact number")]
    [RegularExpression("^[+(]?[0-9][0-9 ()-]{5,28}[0-9]$", ErrorMessage = "Enter a valid contact number.")]
    public string ContactNumber { get; set; } = string.Empty;

    /// <summary>Call only when model validation has passed.</summary>
    public ApplicationDetails ToDetails() => new(
        Reason.Trim(),
        LivingSituation.Trim(),
        string.IsNullOrWhiteSpace(OtherPets) ? null : OtherPets.Trim(),
        ContactNumber.Trim());
}
