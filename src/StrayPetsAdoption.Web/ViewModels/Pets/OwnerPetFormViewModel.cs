using System.ComponentModel.DataAnnotations;

namespace StrayPetsAdoption.Web.ViewModels.Pets;

public class OwnerPetFormViewModel : PetFormViewModel
{
    [Display(Name = "Photo (JPEG, PNG or WebP, up to 5 MB)")]
    public IFormFile? Photo { get; set; }
}
