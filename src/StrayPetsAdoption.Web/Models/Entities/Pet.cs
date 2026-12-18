using System.ComponentModel.DataAnnotations;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Models.Entities;

public class Pet : AuditableEntity
{
    public const int MaxPhotos = 8;

    private readonly List<PetPhoto> _photos = [];

    public required string Name { get; set; }

    public required PetSpecies Species { get; set; }

    public string? Breed { get; set; }

    /// <summary>Months, exact or estimated as <see cref="AgeInformation"/> says; null when the age is unknown (or not yet given on a draft).</summary>
    public int? AgeMonths { get; set; }

    /// <summary>The life stage; it must fit the species (see <see cref="Services.Pets.PetAge.GroupsFor"/>).</summary>
    public PetAgeGroup AgeGroup { get; set; }

    public AgeInformation AgeInformation { get; set; } = AgeInformation.Known;

    public required PetSex Sex { get; set; }

    public required PetSize Size { get; set; }

    /// <summary>A one-line health summary, such as "Healthy, recovering from a skin infection".</summary>
    public required string HealthStatus { get; set; }

    /// <summary>The pet's story: how it was found and what it is like.</summary>
    public required string Story { get; set; }

    /// <summary>"City, Province", built from the three fields below; older listings may have free text.</summary>
    public required string Location { get; set; }

    // From the PSGC lists. Null only on listings created before locations were chosen from them.
    public string? Region { get; set; }

    public string? Province { get; set; }

    public string? CityOrMunicipality { get; set; }

    public PersonalityTraits PersonalityTraits { get; set; }

    public bool IsSpayedNeutered { get; set; }

    public VaccinationStatus VaccinationStatus { get; set; }

    /// <summary>Meaningful for cats only.</summary>
    public FivFelvStatus FivFelvStatus { get; set; }

    public string? MedicalNotes { get; set; }

    /// <summary>The primary photo's address, kept in step by the photo methods for galleries and previews.</summary>
    public string? PhotoUrl { get; private set; }

    /// <summary>In <see cref="PetPhoto.DisplayOrder"/>; loaded only when a query includes it.</summary>
    public IReadOnlyCollection<PetPhoto> Photos => _photos;

    public PetStatus Status { get; private set; } = PetStatus.Available;

    /// <summary>The rescuer wants a foster home; the pet shows as Needs foster whenever no application is pending.</summary>
    public bool IsFosterNeeded { get; private set; }

    public required string RescuerId { get; set; }

    public ApplicationUser? Rescuer { get; private set; }

    public bool IsRemovedByAdmin { get; private set; }

    public string? ModerationNote { get; private set; }

    /// <summary>Withdrawn by its rescuer but kept because it has history.</summary>
    public bool IsArchived { get; private set; }

    /// <summary>
    /// The publishing workflow. Only <see cref="ListingStatus.Approved"/> listings are public. Listings made through
    /// <see cref="Services.Pets.PetManagementService"/> start as a draft or pending review; the default here keeps
    /// listings from before the workflow (and test fixtures) public.
    /// </summary>
    public ListingStatus ListingStatus { get; private set; } = ListingStatus.Approved;

    public DateTimeOffset? SubmittedForReviewAt { get; private set; }

    /// <summary>When an administrator last approved or rejected the listing, and who.</summary>
    public DateTimeOffset? ListingReviewedAt { get; private set; }

    public string? ListingReviewedById { get; private set; }

    /// <summary>The administrator's reason, shown to the author; kept until the listing is sent for review again.</summary>
    public string? RejectionReason { get; private set; }

    /// <summary>Changed by SQL Server on every update; a save based on an older value fails instead of overwriting.</summary>
    [Timestamp]
    public byte[] RowVersion { get; private set; } = [];

    public ICollection<AdoptionApplication> Applications { get; } = new List<AdoptionApplication>();

    /// <summary>Adopted and Reunited are final: no more applications or status changes.</summary>
    public bool IsClosed => Status is PetStatus.Adopted or PetStatus.Reunited;

    public bool IsPosted => ListingStatus == ListingStatus.Approved;

    /// <summary>The author may still change the listing's workflow state: it has not been approved.</summary>
    public bool IsUnpublished => ListingStatus != ListingStatus.Approved;

    public void Archive() => IsArchived = true;

    /// <summary>A listing being created starts as a draft, until it is sent for review.</summary>
    public void StartAsDraft()
    {
        if (Id != 0)
        {
            throw new InvalidOperationException("Only a new listing can start as a draft.");
        }

        ListingStatus = ListingStatus.Draft;
    }

    /// <summary>Puts an unpublished listing back to Draft. An approved listing stays approved.</summary>
    public bool TrySaveAsDraft()
    {
        if (IsPosted)
        {
            return false;
        }

        ListingStatus = ListingStatus.Draft;
        return true;
    }

    /// <summary>Sends a draft or rejected listing (or re-sends a pending one) for review. Check completeness first.</summary>
    public bool TrySubmitForReview(DateTimeOffset now)
    {
        if (IsPosted)
        {
            return false;
        }

        ListingStatus = ListingStatus.PendingReview;
        SubmittedForReviewAt = now;
        RejectionReason = null;
        return true;
    }

    /// <summary>Makes a pending listing public.</summary>
    public bool TryApproveListing(string adminId, DateTimeOffset now)
    {
        if (ListingStatus != ListingStatus.PendingReview)
        {
            return false;
        }

        ListingStatus = ListingStatus.Approved;
        ListingReviewedAt = now;
        ListingReviewedById = adminId;
        RejectionReason = null;
        return true;
    }

    /// <summary>Keeps a pending listing off public pages; the author can edit it and send it again.</summary>
    public bool TryRejectListing(string adminId, DateTimeOffset now, string? reason)
    {
        if (ListingStatus != ListingStatus.PendingReview)
        {
            return false;
        }

        ListingStatus = ListingStatus.Rejected;
        ListingReviewedAt = now;
        ListingReviewedById = adminId;
        RejectionReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        return true;
    }

    /// <summary>
    /// What a listing still needs before it can be sent for review, as messages for its author; empty when complete.
    /// The photos must be loaded.
    /// </summary>
    public IReadOnlyList<string> MissingForReview()
    {
        var missing = new List<string>();
        if (_photos.Count == 0)
        {
            missing.Add("at least one photo");
        }

        if (string.IsNullOrWhiteSpace(HealthStatus))
        {
            missing.Add("a health summary");
        }

        if (string.IsNullOrWhiteSpace(Story))
        {
            missing.Add("the story");
        }

        if (string.IsNullOrWhiteSpace(CityOrMunicipality) && string.IsNullOrWhiteSpace(Location))
        {
            missing.Add("the location");
        }

        if (Services.Pets.PetAge.NeedsMonths(AgeInformation) && AgeMonths is null)
        {
            missing.Add(AgeInformation == AgeInformation.Estimated ? "the estimated age in months" : "the age in months");
        }

        if (!Services.Pets.PetAge.Fits(Species, AgeGroup))
        {
            missing.Add("an age group that fits the species");
        }

        return missing;
    }

    public void SetModerationNote(string? note) => ModerationNote = note;

    public bool TryRemove(string reason)
    {
        if (IsRemovedByAdmin)
        {
            return false;
        }

        IsRemovedByAdmin = true;
        ModerationNote = reason;
        return true;
    }

    public bool TryRestore()
    {
        if (!IsRemovedByAdmin)
        {
            return false;
        }

        IsRemovedByAdmin = false;
        ModerationNote = null;
        return true;
    }

    public void MarkAdopted() => Status = PetStatus.Adopted;

    /// <summary>The verified owner took the pet back. Final.</summary>
    public bool TryMarkReunited()
    {
        if (IsClosed)
        {
            return false;
        }

        Status = PetStatus.Reunited;
        return true;
    }

    /// <summary>Pending while any application is pending, otherwise Available or Needs foster. Adopted and Reunited are final.</summary>
    public void SyncStatusWithApplications(bool hasPendingApplications)
    {
        if (!IsClosed)
        {
            Status = hasPendingApplications ? PetStatus.Pending
                : IsFosterNeeded ? PetStatus.NeedsFoster
                : PetStatus.Available;
        }
    }

    public void SetFosterNeeded(bool needed, bool hasPendingApplications)
    {
        IsFosterNeeded = needed;
        SyncStatusWithApplications(hasPendingApplications);
    }

    // ---- Photos: the collection must be loaded. Exactly one photo is primary whenever there are any.

    public bool CanAddPhoto => _photos.Count < MaxPhotos;

    /// <summary>Adds a photo at the end of the gallery. The first photo becomes primary.</summary>
    public PetPhoto AddPhoto(string url, string? caption = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        if (!CanAddPhoto)
        {
            throw new InvalidOperationException($"A pet can have at most {MaxPhotos} photos.");
        }

        var photo = new PetPhoto
        {
            PhotoUrl = url,
            Caption = CleanCaption(caption),
            DisplayOrder = _photos.Count == 0 ? 0 : _photos.Max(p => p.DisplayOrder) + 1,
            IsPrimary = _photos.Count == 0,
        };
        _photos.Add(photo);
        SyncPhotoUrl();
        return photo;
    }

    /// <summary>Removes a photo; if it was primary, the next one in the gallery becomes primary.</summary>
    /// <returns>The removed photo's address, for deleting the file, or null if the pet has no such photo.</returns>
    public string? RemovePhoto(int photoId)
    {
        var photo = _photos.SingleOrDefault(p => p.Id == photoId);
        if (photo is null)
        {
            return null;
        }

        _photos.Remove(photo);
        if (photo.IsPrimary && _photos.Count > 0)
        {
            _photos.MinBy(p => p.DisplayOrder)!.IsPrimary = true;
        }

        SyncPhotoUrl();
        return photo.PhotoUrl;
    }

    public bool SetPrimaryPhoto(int photoId)
    {
        var photo = _photos.SingleOrDefault(p => p.Id == photoId);
        if (photo is null)
        {
            return false;
        }

        foreach (var other in _photos)
        {
            other.IsPrimary = other == photo;
        }

        SyncPhotoUrl();
        return true;
    }

    public bool SetPhotoCaption(int photoId, string? caption)
    {
        var photo = _photos.SingleOrDefault(p => p.Id == photoId);
        if (photo is null)
        {
            return false;
        }

        photo.Caption = CleanCaption(caption);
        return true;
    }

    /// <summary>Primary first, then in gallery order.</summary>
    public IEnumerable<PetPhoto> PhotosInGalleryOrder() =>
        _photos.OrderByDescending(p => p.IsPrimary).ThenBy(p => p.DisplayOrder);

    private void SyncPhotoUrl() => PhotoUrl = _photos.SingleOrDefault(p => p.IsPrimary)?.PhotoUrl;

    private static string? CleanCaption(string? caption)
    {
        var text = caption?.Trim();
        return string.IsNullOrEmpty(text) ? null
            : text.Length <= PetPhoto.MaxCaptionLength ? text
            : text[..PetPhoto.MaxCaptionLength];
    }
}
