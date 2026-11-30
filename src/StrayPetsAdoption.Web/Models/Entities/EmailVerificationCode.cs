using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Models.Entities;

/// <summary>A single-use code sent by email. Only the hash is ever stored.</summary>
public class EmailVerificationCode : BaseEntity
{
    public required string UserId { get; set; }

    public ApplicationUser? User { get; private set; }

    public required string CodeHash { get; set; }

    public required VerificationPurpose Purpose { get; set; }

    public required DateTimeOffset ExpiresAt { get; set; }

    public bool IsUsed { get; private set; }

    /// <summary>Verification attempts made against this code, right or wrong.</summary>
    public int AttemptCount { get; private set; }
}
