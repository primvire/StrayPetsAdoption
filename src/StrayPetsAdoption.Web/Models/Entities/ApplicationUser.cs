using Microsoft.AspNetCore.Identity;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Models.Entities;

public class ApplicationUser : IdentityUser, IHasCreatedAt
{
    public required string FullName { get; set; }

    /// <summary>The account type chosen at registration; null for the seeded administrator.</summary>
    public UserRole? Role { get; set; }

    public bool IsSuspended { get; private set; }

    public string? SuspensionReason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public ICollection<Pet> Pets { get; } = new List<Pet>();

    public ICollection<AdoptionApplication> AdoptionApplications { get; } = new List<AdoptionApplication>();

    public ICollection<EmailVerificationCode> VerificationCodes { get; } = new List<EmailVerificationCode>();
}
