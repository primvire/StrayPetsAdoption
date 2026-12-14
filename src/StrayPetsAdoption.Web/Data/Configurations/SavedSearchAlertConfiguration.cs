using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Data.Configurations;

public class SavedSearchAlertConfiguration : IEntityTypeConfiguration<SavedSearchAlert>
{
    public void Configure(EntityTypeBuilder<SavedSearchAlert> builder)
    {
        builder.ToTable("SavedSearchAlerts", table =>
        {
            table.HasEnumCheck<PetSpecies>("SavedSearchAlerts", nameof(SavedSearchAlert.Species));
            table.HasEnumCheck<PetSize>("SavedSearchAlerts", nameof(SavedSearchAlert.Size));
            table.HasEnumCheck<PetSex>("SavedSearchAlerts", nameof(SavedSearchAlert.Sex));
        });

        builder.Property(a => a.Name).HasMaxLength(SavedSearchAlert.MaxNameLength);
        builder.Property(a => a.Search).HasMaxLength(100);
        builder.Property(a => a.Species).HasEnumNameConversion();
        builder.Property(a => a.Size).HasEnumNameConversion();
        builder.Property(a => a.Sex).HasEnumNameConversion();
        builder.Property(a => a.Region).HasMaxLength(100);
        builder.Property(a => a.Province).HasMaxLength(100);
        builder.Property(a => a.CityOrMunicipality).HasMaxLength(100);

        builder.HasIndex(a => new { a.UserId, a.CreatedAt });
        builder.HasIndex(a => new { a.IsActive, a.Species });

        // Restrict on AspNetUsers so SQL Server never sees multiple cascade paths.
        builder.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
