using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Services.Moderation;

public class ModerationHistory(ApplicationDbContext db) : IModerationHistory
{
    private IQueryable<ModerationLog> Logs =>
        db.ModerationLogs.AsNoTracking().Include(l => l.Admin).OrderByDescending(l => l.Id);

    public async Task<IReadOnlyList<ModerationLog>> ForUserAsync(string userId) =>
        await Logs.Where(l => l.TargetUserId == userId).ToListAsync();

    public async Task<IReadOnlyList<ModerationLog>> ForPetAsync(int petId) =>
        await Logs.Where(l => l.PetId == petId).ToListAsync();
}
