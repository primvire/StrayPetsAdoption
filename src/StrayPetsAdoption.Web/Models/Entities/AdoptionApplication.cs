using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Models.Entities;

public class AdoptionApplication : AuditableEntity
{
    public required int PetId { get; set; }

    public Pet? Pet { get; private set; }

    public required string AdopterId { get; set; }

    public ApplicationUser? Adopter { get; private set; }

    public required string Reason { get; set; }

    public required string LivingSituation { get; set; }

    public string? OtherPets { get; set; }

    public required string ContactNumber { get; set; }

    // The adopter's address. Null only on applications made before addresses were asked for.
    public string? Region { get; set; }

    public string? Province { get; set; }

    public string? CityOrMunicipality { get; set; }

    public string? Barangay { get; set; }

    public string? StreetAddress { get; set; }

    public string? PostalCode { get; set; }

    public ApplicationStatus Status { get; private set; } = ApplicationStatus.Pending;

    /// <summary>The post-adoption chat; only approved applications have one.</summary>
    public AdoptionConversation? Conversation { get; private set; }

    public HappyTailStory? HappyTail { get; private set; }

    public bool TryApprove() => TryLeavePending(ApplicationStatus.Approved);

    public bool TryReject() => TryLeavePending(ApplicationStatus.Rejected);

    public bool TryWithdraw() => TryLeavePending(ApplicationStatus.Withdrawn);

    /// <summary>Updates answers on a pending application; approved, rejected and withdrawn applications are final.</summary>
    public bool TryUpdateDetails(
        string reason,
        string livingSituation,
        string? otherPets,
        string contactNumber,
        string region,
        string province,
        string cityOrMunicipality,
        string barangay,
        string streetAddress,
        string postalCode)
    {
        if (Status != ApplicationStatus.Pending)
        {
            return false;
        }

        Reason = reason;
        LivingSituation = livingSituation;
        OtherPets = otherPets;
        ContactNumber = contactNumber;
        Region = region;
        Province = province;
        CityOrMunicipality = cityOrMunicipality;
        Barangay = barangay;
        StreetAddress = streetAddress;
        PostalCode = postalCode;
        return true;
    }

    /// <summary>Only pending applications can change; every other status is final.</summary>
    private bool TryLeavePending(ApplicationStatus next)
    {
        if (Status != ApplicationStatus.Pending)
        {
            return false;
        }

        Status = next;
        return true;
    }
}
