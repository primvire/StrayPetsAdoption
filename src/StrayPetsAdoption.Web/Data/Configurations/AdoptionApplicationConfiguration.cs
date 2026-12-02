using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Data.Configurations;

public class AdoptionApplicationConfiguration : IEntityTypeConfiguration<AdoptionApplication>
{
    public void Configure(EntityTypeBuilder<AdoptionApplication> builder)
    {
        builder.ToTable("AdoptionApplications", table =>
            table.HasEnumCheck<ApplicationStatus>("AdoptionApplications", nameof(AdoptionApplication.Status)));

        builder.Property(a => a.Reason).HasMaxLength(2000);
        builder.Property(a => a.LivingSituation).HasMaxLength(1000);
        builder.Property(a => a.OtherPets).HasMaxLength(500);
        builder.Property(a => a.ContactNumber).HasMaxLength(30);
        builder.Property(a => a.Region).HasMaxLength(100);
        builder.Property(a => a.Province).HasMaxLength(100);
        builder.Property(a => a.CityOrMunicipality).HasMaxLength(100);
        builder.Property(a => a.Barangay).HasMaxLength(150);
        builder.Property(a => a.StreetAddress).HasMaxLength(200);
        builder.Property(a => a.PostalCode).HasMaxLength(4).IsFixedLength();
        builder.Property(a => a.Status).HasEnumNameConversion();

        builder.HasIndex(a => new { a.PetId, a.Status });
        builder.HasIndex(a => new { a.AdopterId, a.Status });

        // One active application per adopter per pet; re-applying after Rejected/Withdrawn stays possible.
        builder.HasIndex(a => new { a.PetId, a.AdopterId }, "UX_AdoptionApplications_Pet_Adopter_Pending")
            .IsUnique()
            .HasFilter($"[Status] = N'{nameof(ApplicationStatus.Pending)}'");

        // A pet can be adopted only once, even if two approvals race.
        builder.HasIndex(a => a.PetId, "UX_AdoptionApplications_Pet_Approved")
            .IsUnique()
            .HasFilter($"[Status] = N'{nameof(ApplicationStatus.Approved)}'");

        // Restrict both sides: preserves history and avoids SQL Server's multiple cascade paths.
        // Pets have a query filter, so queries that include Pet must opt out where removed listings matter.
        builder.HasOne(a => a.Pet)
            .WithMany(p => p.Applications)
            .HasForeignKey(a => a.PetId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.Adopter)
            .WithMany(u => u.AdoptionApplications)
            .HasForeignKey(a => a.AdopterId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
