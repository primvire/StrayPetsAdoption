using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Data;

/// <summary>Row locks held until the current transaction ends. Each must be called inside a transaction.</summary>
public static class RowLockExtensions
{
    /// <summary>
    /// Loads a pet, including one removed by an administrator, and holds an update lock on its row, so changes
    /// to one pet and its applications run one at a time.
    /// </summary>
    public static async Task<Pet?> LockPetAsync(this ApplicationDbContext db, int petId)
    {
        RequireTransaction(db);

        // Other providers are only used by the automated tests, which make one change at a time.
        if (!db.Database.IsSqlServer())
        {
            return await db.Pets.IncludingRemovedPets().SingleOrDefaultAsync(p => p.Id == petId);
        }

        var pets = await db.Pets
            .FromSql($"SELECT * FROM Pets WITH (UPDLOCK, ROWLOCK) WHERE Id = {petId}")
            .IncludingRemovedPets()
            .ToListAsync();
        return pets.SingleOrDefault();
    }

    /// <summary>Makes transactions for one user run one at a time.</summary>
    public static async Task LockUserAsync(this ApplicationDbContext db, string userId)
    {
        RequireTransaction(db);

        if (db.Database.IsSqlServer())
        {
            await db.Database.ExecuteSqlAsync($"SELECT 1 FROM AspNetUsers WITH (UPDLOCK, HOLDLOCK) WHERE Id = {userId}");
        }
    }

    private static void RequireTransaction(ApplicationDbContext db)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A row can only be locked inside a transaction.");
        }
    }
}
