using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Data;

public static class PetLockExtensions
{
    /// <summary>
    /// Loads a pet and holds an update lock on its row until the current transaction ends, so changes
    /// to one pet and its applications run one at a time. Must be called inside a transaction.
    /// </summary>
    public static async Task<Pet?> LockPetAsync(this ApplicationDbContext db, int petId)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A pet can only be locked inside a transaction.");
        }

        var pets = await db.Pets
            .FromSql($"SELECT * FROM Pets WITH (UPDLOCK, ROWLOCK) WHERE Id = {petId}")
            .ToListAsync();
        return pets.SingleOrDefault();
    }
}
