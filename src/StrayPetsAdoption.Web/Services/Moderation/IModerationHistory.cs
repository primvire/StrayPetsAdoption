using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Services.Moderation;

public interface IModerationHistory
{
    Task<IReadOnlyList<ModerationLog>> ForUserAsync(string userId);

    Task<IReadOnlyList<ModerationLog>> ForPetAsync(int petId);

    /// <summary>
    /// One page of recorded actions, newest first, for the audit log page. The search matches the reason, the
    /// administrator's or member's email, or the pet's name. Filtering, ordering, the count and the page are all
    /// done by the database.
    /// </summary>
    Task<PagedResult<AuditLogEntry>> SearchAsync(AuditLogQuery query);

    /// <summary>The same search at the default page size.</summary>
    Task<PagedResult<AuditLogEntry>> SearchAsync(ModerationAction? action, string? search, int pageNumber) =>
        SearchAsync(AuditLogQuery.Create(action, search, pageNumber));
}

/// <summary>One audit log row, with the names it points to. Removed listings are named too.</summary>
public record AuditLogEntry(
    int Id,
    DateTimeOffset CreatedAt,
    string? AdminEmail,
    ModerationAction Action,
    string Reason,
    string? TargetUserId,
    string? TargetEmail,
    int? PetId,
    string? PetName);
