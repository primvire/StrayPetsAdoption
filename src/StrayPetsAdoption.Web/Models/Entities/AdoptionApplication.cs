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

    public ApplicationStatus Status { get; private set; } = ApplicationStatus.Pending;

    public bool TryApprove() => TryLeavePending(ApplicationStatus.Approved);

    public bool TryReject() => TryLeavePending(ApplicationStatus.Rejected);

    public bool TryWithdraw() => TryLeavePending(ApplicationStatus.Withdrawn);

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
