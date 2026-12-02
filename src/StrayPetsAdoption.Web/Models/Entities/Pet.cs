using System.ComponentModel.DataAnnotations;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Models.Entities;

public class Pet : AuditableEntity
{
    public required string Name { get; set; }

    public required PetSpecies Species { get; set; }

    public string? Breed { get; set; }

    public required int AgeMonths { get; set; }

    public required PetSex Sex { get; set; }

    public required PetSize Size { get; set; }

    public required string HealthStatus { get; set; }

    public required string Description { get; set; }

    public required string Location { get; set; }

    public string? PhotoUrl { get; set; }

    public PetStatus Status { get; private set; } = PetStatus.Available;

    public required string RescuerId { get; set; }

    public ApplicationUser? Rescuer { get; private set; }

    public bool IsRemovedByAdmin { get; private set; }

    public string? ModerationNote { get; private set; }

    /// <summary>Withdrawn by its rescuer but kept because it has history.</summary>
    public bool IsArchived { get; private set; }

    /// <summary>Changed by SQL Server on every update; a save based on an older value fails instead of overwriting.</summary>
    [Timestamp]
    public byte[] RowVersion { get; private set; } = [];

    public ICollection<AdoptionApplication> Applications { get; } = new List<AdoptionApplication>();

    public void Archive() => IsArchived = true;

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

    /// <summary>Pending while any application is pending, otherwise Available. Adopted is final.</summary>
    public void SyncStatusWithApplications(bool hasPendingApplications)
    {
        if (Status != PetStatus.Adopted)
        {
            Status = hasPendingApplications ? PetStatus.Pending : PetStatus.Available;
        }
    }
}
