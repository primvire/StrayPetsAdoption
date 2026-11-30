using System.ComponentModel.DataAnnotations;

namespace StrayPetsAdoption.Web.ViewModels.Profile;

public class ValidIdFormViewModel
{
    [Required(ErrorMessage = "Choose an image of your ID.")]
    public IFormFile? ValidId { get; set; }
}
