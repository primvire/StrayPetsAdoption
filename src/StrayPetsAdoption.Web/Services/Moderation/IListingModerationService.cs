using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Services.Moderation;

public interface IListingModerationService
{
    Task<PagedResult<Pet>> SearchAsync(string? search, bool removedOnly, int pageNumber);

    Task<Pet?> FindAsync(int petId);

    Task<ModerationResult> EditAsync(int petId, string adminId, ListingEdit edit, string reason);

    /// <summary>Hides the listing from everyone but its owner.</summary>
    Task<ModerationResult> RemoveAsync(int petId, string adminId, string reason);

    Task<ModerationResult> RestoreAsync(int petId, string adminId, string reason);

    /// <summary>Listings sent for review, oldest first.</summary>
    Task<PagedResult<Pet>> ReviewQueueAsync(int pageNumber);

    /// <summary>Makes a complete listing that is pending review public, and sends matching saved-search alerts.</summary>
    Task<ModerationResult> ApproveAsync(int petId, string adminId);

    /// <summary>Keeps a pending listing off public pages, with an optional reason the author sees.</summary>
    Task<ModerationResult> RejectAsync(int petId, string adminId, string? reason);
}
