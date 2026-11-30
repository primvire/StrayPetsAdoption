using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Models.Entities;

/// <summary>Append-only record of who did what, when (CreatedAt) and why.</summary>
public class ModerationLog : BaseEntity
{
    public required string AdminId { get; init; }

    public ApplicationUser? Admin { get; private set; }

    public required ModerationAction Action { get; init; }

    public string? TargetUserId { get; init; }

    public int? PetId { get; init; }

    public required string Reason { get; init; }
}
