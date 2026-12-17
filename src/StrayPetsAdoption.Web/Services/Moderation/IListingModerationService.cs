using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Services.Moderation;

public enum AdminListingFilter
{
    All = 0,
    PendingApproval = 1,
    Approved = 2,
    Rejected = 3,
    Removed = 4,
}

public interface IListingModerationService
{
    Task<PagedResult<Pet>> SearchAsync(string? search, AdminListingFilter filter, int pageNumber);

    Task<PagedResult<Pet>> SearchAsync(string? search, bool removedOnly, int pageNumber) =>
        SearchAsync(search, removedOnly ? AdminListingFilter.Removed : AdminListingFilter.All, pageNumber);

    Task<Pet?> FindAsync(int petId);

    Task<int> CountPendingApprovalAsync();

    Task<ModerationResult> ApproveAsync(int petId, string adminId, string? reason = null);

    Task<ModerationResult> RejectAsync(int petId, string adminId, string reason);

    Task<ModerationResult> EditAsync(int petId, string adminId, ListingEdit edit, string reason);

    /// <summary>Hides the listing from everyone but its owner.</summary>
    Task<ModerationResult> RemoveAsync(int petId, string adminId, string reason);

    Task<ModerationResult> RestoreAsync(int petId, string adminId, string reason);
}
