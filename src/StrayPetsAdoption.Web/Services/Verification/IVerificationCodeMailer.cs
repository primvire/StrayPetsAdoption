using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Verification;

public interface IVerificationCodeMailer
{
    /// <summary>Issues and emails a code. Returns false when rate limited or undeliverable.</summary>
    Task<bool> SendAsync(ApplicationUser user, VerificationPurpose purpose);
}
