using System.ComponentModel.DataAnnotations;

namespace StrayPetsAdoption.Web.Models.Enums;

/// <summary>
/// Where a listing is in the publishing workflow. Separate from <see cref="PetStatus"/>, which is the pet's adoption
/// state. Only <see cref="Approved"/> listings are public.
/// </summary>
public enum ListingStatus
{
    /// <summary>Saved by its author, not yet sent for review. May be incomplete.</summary>
    Draft = 1,

    /// <summary>Sent for review; an administrator must approve it before it is public.</summary>
    [Display(Name = "Pending review")]
    PendingReview = 2,

    /// <summary>Approved by an administrator and public.</summary>
    [Display(Name = "Posted")]
    Approved = 3,

    /// <summary>Turned down by an administrator; the author may edit it and send it again.</summary>
    Rejected = 4,
}
