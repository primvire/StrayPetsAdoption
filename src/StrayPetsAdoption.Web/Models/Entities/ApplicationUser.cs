using Microsoft.AspNetCore.Identity;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Models.Entities;

public class ApplicationUser : IdentityUser, IHasCreatedAt
{
    /// <summary>The whole name as shown and searched: <see cref="PersonName.Compose"/> of the parts below.</summary>
    public required string FullName { get; set; }

    // Name parts from registration. Null on accounts created before they were collected, which keep FullName only.
    public string? GivenName { get; private set; }

    public string? Surname { get; private set; }

    /// <summary>Jr., Sr., II and so on; null when there is none.</summary>
    public string? Suffix { get; private set; }

    /// <summary>Stores the parts and rebuilds <see cref="FullName"/> from them.</summary>
    public void SetName(string givenName, string surname, string? suffix)
    {
        GivenName = PersonName.Tidy(givenName);
        Surname = PersonName.Tidy(surname);
        Suffix = PersonName.NormalizeSuffix(suffix);
        FullName = PersonName.Compose(GivenName, Surname, Suffix);
    }

    /// <summary>The account type; null for the seeded administrator.</summary>
    public UserRole? Role { get; set; }

    public bool IsSuspended { get; private set; }

    public string? SuspensionReason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When the member agreed to the Terms of Service and Privacy Policy; null for accounts created before.</summary>
    public DateTimeOffset? AcceptedTermsAt { get; private set; }

    /// <summary>Date of birth collected at registration to enforce the 18+ age requirement; null for older accounts.</summary>
    public DateOnly? DateOfBirth { get; private set; }

    public void SetDateOfBirth(DateOnly dateOfBirth) => DateOfBirth = dateOfBirth;

    /// <summary>The <see cref="Common.LegalTerms"/> version agreed to.</summary>
    public string? TermsVersion { get; private set; }

    /// <summary>Null until the member first saves their public profile.</summary>
    public UserProfile? Profile { get; private set; }

    public IdVerificationStatus IdVerificationStatus { get; private set; } = IdVerificationStatus.Pending;

    /// <summary>Null until an ID is uploaded (accounts that predate ID verification).</summary>
    public string? ValidIdFileName { get; private set; }

    /// <summary>
    /// The photo of the member holding their ID, stored encrypted like the ID. Submitted and reviewed with the ID;
    /// null for accounts that predate it.
    /// </summary>
    public string? IdSelfieFileName { get; private set; }

    public string? IdRejectionReason { get; private set; }

    public string? IdReviewedByAdminId { get; private set; }

    public DateTimeOffset? IdReviewedAt { get; private set; }

    public ShelterVerificationStatus ShelterVerificationStatus { get; private set; } = ShelterVerificationStatus.None;

    public string? ShelterName { get; private set; }

    public string? ShelterCertificateFileName { get; private set; }

    public string? ShelterRejectionReason { get; private set; }

    public string? ShelterReviewedByAdminId { get; private set; }

    public DateTimeOffset? ShelterReviewedAt { get; private set; }

    public string? PendingEmail { get; private set; }

    public DateTimeOffset? PendingEmailExpiresAt { get; private set; }

    public ICollection<Pet> Pets { get; } = new List<Pet>();

    public ICollection<AdoptionApplication> AdoptionApplications { get; } = new List<AdoptionApplication>();

    public ICollection<EmailVerificationCode> VerificationCodes { get; } = new List<EmailVerificationCode>();

    /// <summary>A shelter needs both its ID and its certificate approved; everyone else needs the ID.</summary>
    public bool IsVerified => Role is not null
        && IdVerificationStatus == IdVerificationStatus.Approved
        && (Role != UserRole.Shelter || ShelterVerificationStatus == ShelterVerificationStatus.Approved);

    public string? VerifiedBadge => IsVerified && !IsSuspended ? $"Verified {Role}" : null;

    public string DisplayName => IsVerified && Role == UserRole.Shelter ? ShelterName ?? FullName : FullName;

    public bool HasPendingValidId =>
        IdVerificationStatus == IdVerificationStatus.Pending && ValidIdFileName is not null;

    public bool HasPendingShelterCertificate => ShelterVerificationStatus == ShelterVerificationStatus.Pending;

    public bool CanSubmitValidId => Role is not null
        && IdVerificationStatus != IdVerificationStatus.Approved
        && !HasPendingValidId;

    public bool CanSubmitShelterCertificate =>
        ShelterVerificationStatus is ShelterVerificationStatus.None or ShelterVerificationStatus.Rejected
        && (Role == UserRole.Shelter || (Role == UserRole.Rescuer && IsVerified));

    public void AcceptTerms(string version, DateTimeOffset acceptedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        TermsVersion = version;
        AcceptedTermsAt = acceptedAt;
    }

    /// <param name="selfieFileName">The photo of the member holding this ID; it replaces any earlier one.</param>
    public bool TrySubmitValidId(string fileName, string? selfieFileName = null)
    {
        if (!CanSubmitValidId)
        {
            return false;
        }

        IdVerificationStatus = IdVerificationStatus.Pending;
        ValidIdFileName = fileName;
        IdSelfieFileName = selfieFileName;
        IdRejectionReason = null;
        IdReviewedByAdminId = null;
        IdReviewedAt = null;
        return true;
    }

    /// <summary>Records the decision; a null <paramref name="rejectionReason"/> approves.</summary>
    public bool TryReviewValidId(string adminId, string? rejectionReason, DateTimeOffset now)
    {
        if (!HasPendingValidId)
        {
            return false;
        }

        IdVerificationStatus = rejectionReason is null ? IdVerificationStatus.Approved : IdVerificationStatus.Rejected;
        IdRejectionReason = rejectionReason;
        IdReviewedByAdminId = adminId;
        IdReviewedAt = now;
        return true;
    }

    public bool TrySubmitShelterCertificate(string shelterName, string fileName)
    {
        if (!CanSubmitShelterCertificate)
        {
            return false;
        }

        ShelterVerificationStatus = ShelterVerificationStatus.Pending;
        ShelterName = shelterName;
        ShelterCertificateFileName = fileName;
        ShelterRejectionReason = null;
        ShelterReviewedByAdminId = null;
        ShelterReviewedAt = null;
        return true;
    }

    /// <summary>
    /// Records the decision; a null <paramref name="rejectionReason"/> approves and makes the account a Shelter.
    /// The caller keeps the Identity role in step.
    /// </summary>
    public bool TryReviewShelter(string adminId, string? rejectionReason, DateTimeOffset now)
    {
        if (!HasPendingShelterCertificate)
        {
            return false;
        }

        if (rejectionReason is null)
        {
            ShelterVerificationStatus = ShelterVerificationStatus.Approved;
            Role = UserRole.Shelter;
        }
        else
        {
            ShelterVerificationStatus = ShelterVerificationStatus.Rejected;
        }

        ShelterRejectionReason = rejectionReason;
        ShelterReviewedByAdminId = adminId;
        ShelterReviewedAt = now;
        return true;
    }

    public bool TrySuspend(string reason)
    {
        if (IsSuspended)
        {
            return false;
        }

        IsSuspended = true;
        SuspensionReason = reason;
        return true;
    }

    public bool TryReinstate()
    {
        if (!IsSuspended)
        {
            return false;
        }

        IsSuspended = false;
        SuspensionReason = null;
        return true;
    }

    public void StartEmailChange(string newEmail, DateTimeOffset expiresAt)
    {
        PendingEmail = newEmail;
        PendingEmailExpiresAt = expiresAt;
    }

    public void ClearPendingEmail()
    {
        PendingEmail = null;
        PendingEmailExpiresAt = null;
    }

    public string? ClearValidIdFile()
    {
        var previous = ValidIdFileName;
        ValidIdFileName = null;
        return previous;
    }

    /// <summary>The stored file of one kind of verification document, or null when there is none.</summary>
    public string? FileNameOf(VerificationDocumentType type) => type switch
    {
        VerificationDocumentType.ValidId => ValidIdFileName,
        VerificationDocumentType.IdSelfie => IdSelfieFileName,
        VerificationDocumentType.ShelterCertificate => ShelterCertificateFileName,
        _ => null,
    };

    public string? ClearIdSelfieFile()
    {
        var previous = IdSelfieFileName;
        IdSelfieFileName = null;
        return previous;
    }

    public string? ClearShelterCertificateFile()
    {
        var previous = ShelterCertificateFileName;
        ShelterCertificateFileName = null;
        return previous;
    }

    /// <summary>
    /// Removes personal identifiers and credentials while retaining the primary key so closed adoption records,
    /// chats, questions and moderation logs stay intact.
    /// </summary>
    public void AnonymizeAsDeleted(string placeholderEmail)
    {
        SetName("Deleted", "User", suffix: null);
        ShelterName = null;
        Email = placeholderEmail;
        NormalizedEmail = placeholderEmail.ToUpperInvariant();
        UserName = placeholderEmail;
        NormalizedUserName = placeholderEmail.ToUpperInvariant();
        EmailConfirmed = false;
        PhoneNumber = null;
        PhoneNumberConfirmed = false;
        DateOfBirth = null;
        PasswordHash = null;
        LockoutEnabled = true;
        LockoutEnd = DateTimeOffset.MaxValue;
        SecurityStamp = Guid.NewGuid().ToString("N");
        ConcurrencyStamp = Guid.NewGuid().ToString("N");
        ClearPendingEmail();
        IsSuspended = true;
        SuspensionReason = "Account deleted by member.";
    }
}
