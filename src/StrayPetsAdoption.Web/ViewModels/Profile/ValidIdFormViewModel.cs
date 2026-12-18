using System.ComponentModel.DataAnnotations;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Accounts;
using StrayPetsAdoption.Web.Validation;

namespace StrayPetsAdoption.Web.ViewModels.Profile;

public class ValidIdFormViewModel
{
    [Required(ErrorMessage = "Choose an image of your ID.")]
    public IFormFile? ValidId { get; set; }

    [Required(ErrorMessage = AccountService.IdSelfieRequiredMessage)]
    [VerificationUpload(VerificationDocumentType.IdSelfie)]
    public IFormFile? IdSelfie { get; set; }
}
