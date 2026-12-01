using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Data;

/// <summary>Row locks, held until the current transaction ends.</summary>
public static class RowLockExtensions
{
    /// <summary>
    /// Loads a pet and holds an update lock on its row until the current transaction ends, so changes
    /// to one pet and its applications run one at a time. Must be called inside a transaction.
    /// </summary>
    public static async Task<Pet?> LockPetAsync(this ApplicationDbContext db, int petId)
    {
        RequireTransaction(db);

        var pets = await db.Pets
            .FromSql($"""SELECT * FROM "Pets" WHERE "Id" = {petId} FOR UPDATE""")
            .ToListAsync();
        return pets.SingleOrDefault();
    }

    /// <summary>Makes transactions for one user run one at a time. Must be called inside a transaction.</summary>
    public static Task LockUserAsync(this ApplicationDbContext db, string userId)
    {
        RequireTransaction(db);
        return db.Database.ExecuteSqlAsync($"""SELECT 1 FROM "AspNetUsers" WHERE "Id" = {userId} FOR UPDATE""");
    }

    private static void RequireTransaction(ApplicationDbContext db)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A row can only be locked inside a transaction.");
        }
    }
}
