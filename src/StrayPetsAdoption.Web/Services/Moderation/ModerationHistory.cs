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

    public Task<PagedResult<AuditLogEntry>> SearchAsync(ModerationAction? action, string? search, int pageNumber) =>
        SearchAsync(AuditLogQuery.Create(action, search, pageNumber));

    public async Task<PagedResult<AuditLogEntry>> SearchAsync(AuditLogQuery query)
    {
        // Pets are looked up past the removed-listing filter: the log must still name a removed listing.
        var pets = db.Pets.IncludingRemovedPets();
        var logs = db.ModerationLogs.AsNoTracking();
        if (query.Action is { } chosen)
        {
            logs = logs.Where(l => l.Action == chosen);
        }

        if (query.Search is { } text)
        {
            logs = logs.Where(l => l.Reason.Contains(text)
                || l.Admin!.Email!.Contains(text)
                || db.Users.Any(u => u.Id == l.TargetUserId && u.Email!.Contains(text))
                || pets.Any(p => p.Id == l.PetId && p.Name.Contains(text)));
        }

        // Filtered and sorted on the log rows (index IX_ModerationLogs_CreatedAt_Id, or _Action_CreatedAt_Id when
        // an action is chosen); the names are looked up for the page's rows only.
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
            .ToPagedResultAsync(query.Page);
    }
}
