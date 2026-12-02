using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Moderation;
using StrayPetsAdoption.Web.ViewModels.Pets;

namespace StrayPetsAdoption.Web.Areas.Admin.ViewModels;

public class ListingEditViewModel : PetFormViewModel
{
    [StringLength(1000), Display(Name = "Moderation note (the owner sees it only while the listing is removed)")]
    public string? ModerationNote { get; set; }

    /// <summary>Ticked "Delete" boxes in the photo list.</summary>
    public List<int> RemovePhotoIds { get; set; } = [];

    [Required(ErrorMessage = "Enter a reason."), StringLength(500), Display(Name = "Reason (audit log)")]
    public string Reason { get; set; } = string.Empty;

    /// <summary>Display only; set by the controller.</summary>
    [ValidateNever]
    public Pet Pet { get; set; } = null!;

    /// <summary>Display only; set by the controller.</summary>
    [ValidateNever]
    public IReadOnlyList<ModerationLog> History { get; set; } = [];

    /// <summary>Display only: the adoption chat, when the pet has been adopted.</summary>
    [ValidateNever]
    public int? ConversationId { get; set; }

    public ListingEdit ToEdit() => new(
        ToDetails(), string.IsNullOrWhiteSpace(ModerationNote) ? null : ModerationNote.Trim(), RemovePhotoIds, GetRowVersion());
}
