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

    public required int AgeMonths { get; set; }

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

    public ListingApprovalStatus ApprovalStatus { get; private set; } = ListingApprovalStatus.Pending;

    public string? ListingRejectionReason { get; private set; }

    public DateTimeOffset? ListingReviewedAt { get; private set; }

    public string? ListingReviewedByAdminId { get; private set; }

    /// <summary>Withdrawn by its rescuer but kept because it has history.</summary>
    public bool IsArchived { get; private set; }

    /// <summary>Changed by SQL Server on every update; a save based on an older value fails instead of overwriting.</summary>
    [Timestamp]
    public byte[] RowVersion { get; private set; } = [];

    public ICollection<AdoptionApplication> Applications { get; } = new List<AdoptionApplication>();

    /// <summary>Adopted and Reunited are final: no more applications or status changes.</summary>
    public bool IsClosed => Status is PetStatus.Adopted or PetStatus.Reunited;

    public bool IsPendingApproval => ApprovalStatus == ListingApprovalStatus.Pending;

    public bool IsApprovalRejected => ApprovalStatus == ListingApprovalStatus.Rejected;

    public bool IsApprovedListing => ApprovalStatus == ListingApprovalStatus.Approved;

    public void Archive() => IsArchived = true;

    public void SetModerationNote(string? note) => ModerationNote = note;

    /// <summary>Approves a pending or previously rejected listing so it can appear publicly.</summary>
    public bool TryApproveListing(string adminId, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(adminId);
        if (IsArchived || IsRemovedByAdmin || ApprovalStatus == ListingApprovalStatus.Approved)
        {
            return false;
        }

        ApprovalStatus = ListingApprovalStatus.Approved;
        ListingRejectionReason = null;
        ListingReviewedAt = now;
        ListingReviewedByAdminId = adminId;
        return true;
    }

    /// <summary>Rejects a pending listing so the owner can revise and resubmit it.</summary>
    public bool TryRejectListing(string adminId, string reason, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(adminId);
        if (IsArchived || IsRemovedByAdmin || ApprovalStatus != ListingApprovalStatus.Pending)
        {
            return false;
        }

        var trimmed = reason?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return false;
        }

        ApprovalStatus = ListingApprovalStatus.Rejected;
        ListingRejectionReason = trimmed;
        ListingReviewedAt = now;
        ListingReviewedByAdminId = adminId;
        return true;
    }

    /// <summary>Returns a rejected listing to pending admin review after the owner updates it.</summary>
    public bool ResubmitForApproval()
    {
        if (ApprovalStatus != ListingApprovalStatus.Rejected)
        {
            return false;
        }

        ApprovalStatus = ListingApprovalStatus.Pending;
        ListingRejectionReason = null;
        ListingReviewedAt = null;
        ListingReviewedByAdminId = null;
        return true;
    }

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
