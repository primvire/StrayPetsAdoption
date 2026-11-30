using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Services.Moderation;

public interface IUserModerationService
{
    Task<PagedResult<ApplicationUser>> SearchAsync(string? search, bool suspendedOnly, int pageNumber);

    Task<ApplicationUser?> FindAsync(string userId);

    /// <summary>Suspends a member and ends their open sessions. Administrators cannot be suspended.</summary>
    Task<ModerationResult> SuspendAsync(string userId, string adminId, string reason);

    Task<ModerationResult> ReinstateAsync(string userId, string adminId, string reason);
}
