using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Data.Configurations;

public class SavedPetConfiguration : IEntityTypeConfiguration<SavedPet>
{
    public void Configure(EntityTypeBuilder<SavedPet> builder)
    {
        builder.ToTable("SavedPets", table => table.HasEnumCheck<SavedPetTag>("SavedPets", nameof(SavedPet.Tag)));
        builder.Property(s => s.Tag).HasEnumNameConversion();
        builder.Property(s => s.Note).HasMaxLength(SavedPet.MaxNoteLength);

        // A pet is saved once per member; the index also serves "my saved pets, newest first".
        builder.HasIndex(s => new { s.UserId, s.PetId }).IsUnique();
        builder.HasIndex(s => new { s.UserId, s.SavedAt });
        builder.HasIndex(s => s.PetId);

        // Like the pet itself, a save of an administrator-removed pet is hidden everywhere; restoring the listing
        // brings it back. Same filter name, so IncludingRemovedPets() lifts both.
        builder.HasQueryFilter(QueryFilters.HideRemovedPets, s => !s.Pet!.IsRemovedByAdmin);

        // Restrict to the user, like every other key to AspNetUsers, so SQL Server never sees multiple cascade
        // paths and nothing disappears with an account. Deleting a listing (allowed only while it has no history)
        // removes its saves with it.
        builder.HasOne(s => s.User).WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Pet).WithMany().HasForeignKey(s => s.PetId).OnDelete(DeleteBehavior.Cascade);
    }
}
