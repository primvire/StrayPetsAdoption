using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Services.Moderation;

public class ModerationHistory(ApplicationDbContext db) : IModerationHistory
{
    private IQueryable<ModerationLog> Logs =>
        db.ModerationLogs.AsNoTracking().Include(l => l.Admin).OrderByDescending(l => l.Id);

    public async Task<IReadOnlyList<ModerationLog>> ForUserAsync(string userId) =>
        await Logs.Where(l => l.TargetUserId == userId).ToListAsync();

    public async Task<IReadOnlyList<ModerationLog>> ForPetAsync(int petId) =>
        await Logs.Where(l => l.PetId == petId).ToListAsync();

    public const int AuditPageSize = 25;

    public async Task<PagedResult<AuditLogEntry>> SearchAsync(ModerationAction? action, string? search, int pageNumber)
    {
        // Pets are looked up past the removed-listing filter: the log must still name a removed listing.
        var pets = db.Pets.IncludingRemovedPets();
        var logs = db.ModerationLogs.AsNoTracking();
        if (action is { } chosen)
        {
            logs = logs.Where(l => l.Action == chosen);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim();
            logs = logs.Where(l => l.Reason.Contains(text)
                || l.Admin!.Email!.Contains(text)
                || db.Users.Any(u => u.Id == l.TargetUserId && u.Email!.Contains(text))
                || pets.Any(p => p.Id == l.PetId && p.Name.Contains(text)));
        }

        // Filtered and sorted on the log rows; the names are looked up for the page only.
        return await logs
            .OrderByDescending(l => l.CreatedAt)
            .ThenByDescending(l => l.Id)
            .Select(l => new AuditLogEntry(
                l.Id,
                l.CreatedAt,
                l.Admin!.Email,
                l.Action,
                l.Reason,
                l.TargetUserId,
                db.Users.Where(u => u.Id == l.TargetUserId).Select(u => u.Email).FirstOrDefault(),
                l.PetId,
                pets.Where(p => p.Id == l.PetId).Select(p => p.Name).FirstOrDefault()))
            .ToPagedResultAsync(pageNumber, AuditPageSize);
    }
}
