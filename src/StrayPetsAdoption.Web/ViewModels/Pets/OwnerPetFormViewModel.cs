using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;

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

    public const string DraftIntent = "draft";

    public const string SubmitIntent = "submit";

    /// <summary>Which button was pressed: <see cref="DraftIntent"/> or <see cref="SubmitIntent"/>; empty for a plain Save.</summary>
    public string? Intent { get; set; }

    /// <summary>Edit only, display: the listing's review state.</summary>
    [ValidateNever]
    public ListingStatus? ListingStatus { get; set; }

    /// <summary>Edit only, display: why an administrator rejected the listing.</summary>
    [ValidateNever]
    public string? RejectionReason { get; set; }

    /// <summary>What the pressed button asks for. A new listing is sent for review unless saved as a draft.</summary>
    public ListingSaveMode SaveMode(bool isNew) => Intent?.Trim().ToLowerInvariant() switch
    {
        DraftIntent => ListingSaveMode.Draft,
        SubmitIntent => ListingSaveMode.Submit,
        _ => isNew ? ListingSaveMode.Submit : ListingSaveMode.Keep,
    };

    /// <summary>Edit only, display: the photos the listing has, main photo first.</summary>
    [ValidateNever]
    public IReadOnlyList<PetPhoto> ExistingPhotos { get; set; } = [];

    /// <summary>Edit only, display: the listing being edited.</summary>
    [ValidateNever]
    public int? PetId { get; set; }

    /// <summary>How many more photos the form may take.</summary>
    public int PhotosLeft => Math.Max(Pet.MaxPhotos - ExistingPhotos.Count, 0);
}
