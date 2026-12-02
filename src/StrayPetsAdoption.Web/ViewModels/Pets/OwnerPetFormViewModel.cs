using System.ComponentModel.DataAnnotations;

namespace StrayPetsAdoption.Web.ViewModels.Pets;

public class OwnerPetFormViewModel : PetFormViewModel
{
    /// <summary>Create only: the first, primary photo. More are added on the Photos page.</summary>
    [Display(Name = "Main photo (JPEG, PNG or WebP, up to 5 MB)")]
    public IFormFile? Photo { get; set; }

    [Display(Name = "Also looking for a foster home")]
    public bool FosterNeeded { get; set; }
}
