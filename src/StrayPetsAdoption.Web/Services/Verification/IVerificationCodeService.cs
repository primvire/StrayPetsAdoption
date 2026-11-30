using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Verification;

public interface IVerificationCodeService
{
    /// <summary>Replaces any unused code with a new one. Returns null when the user is rate limited.</summary>
    Task<string?> IssueAsync(ApplicationUser user, VerificationPurpose purpose);

    /// <summary>Counts an attempt and, when the code matches, consumes it.</summary>
    Task<bool> VerifyAsync(ApplicationUser user, VerificationPurpose purpose, string code);
}
