using System.ComponentModel.DataAnnotations;

namespace StrayPetsAdoption.Web.ViewModels.Profile;

public class ShelterFormViewModel
{
    [Required(ErrorMessage = "Enter the shelter name."), StringLength(150), Display(Name = "Shelter name")]
    public string ShelterName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose the shelter certificate."), Display(Name = "Shelter certificate")]
    public IFormFile? ShelterCertificate { get; set; }
}
