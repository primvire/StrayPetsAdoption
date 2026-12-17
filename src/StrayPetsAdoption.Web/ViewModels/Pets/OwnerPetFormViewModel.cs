using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.ViewModels.Pets;

/// <summary>The rescuer's List a pet and Edit listing form.</summary>
public class OwnerPetFormViewModel : PetFormViewModel
{
    public const string PhotosLabel = "Photos (JPG, PNG, or WebP, up to 5 MB each)";

    /// <summary>
    /// Create: the listing's photos, at least one. Edit: photos to add to the ones it has. Up to
    /// <see cref="Pet.MaxPhotos"/> in all; each is checked and re-encoded by the photo storage.
    /// </summary>
    [Display(Name = PhotosLabel)]
    public List<IFormFile> Photos { get; set; } = [];

    /// <summary>Create only: which of <see cref="Photos"/> is the main (cover) photo; the preview sets it.</summary>
    public int PrimaryPhotoIndex { get; set; }

    [Display(Name = "Also looking for a foster home")]
    public bool FosterNeeded { get; set; }

    /// <summary>Edit only, display: the photos the listing has, main photo first.</summary>
    [ValidateNever]
    public IReadOnlyList<PetPhoto> ExistingPhotos { get; set; } = [];

    /// <summary>Edit only, display: the listing being edited.</summary>
    [ValidateNever]
    public int? PetId { get; set; }

    /// <summary>Edit only, display: current admin approval state of this listing.</summary>
    [ValidateNever]
    public ListingApprovalStatus ApprovalStatus { get; set; } = ListingApprovalStatus.Pending;

    /// <summary>Edit only, display: administrator feedback when a listing was rejected.</summary>
    [ValidateNever]
    public string? RejectionReason { get; set; }

    /// <summary>How many more photos the form may take.</summary>
    public int PhotosLeft => Math.Max(Pet.MaxPhotos - ExistingPhotos.Count, 0);
}
