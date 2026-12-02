using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Services.Moderation;

public interface IModerationHistory
{
    Task<IReadOnlyList<ModerationLog>> ForUserAsync(string userId);

    Task<IReadOnlyList<ModerationLog>> ForPetAsync(int petId);

    /// <summary>
    /// Every recorded action, newest first, for the audit log page. <paramref name="search"/> matches the reason,
    /// the administrator's or member's email, or the pet's name.
    /// </summary>
    Task<PagedResult<AuditLogEntry>> SearchAsync(ModerationAction? action, string? search, int pageNumber);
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
