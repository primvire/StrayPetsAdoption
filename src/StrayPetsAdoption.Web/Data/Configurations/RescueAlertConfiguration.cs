using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Data.Configurations;

public class RescueAlertConfiguration : IEntityTypeConfiguration<RescueAlert>
{
    public void Configure(EntityTypeBuilder<RescueAlert> builder)
    {
        builder.ToTable("RescueAlerts", table =>
        {
            table.HasEnumCheck<RescueAlertUrgency>("RescueAlerts", nameof(RescueAlert.Urgency));
            table.HasEnumCheck<RescueAlertStatus>("RescueAlerts", nameof(RescueAlert.Status));
        });

        builder.Property(a => a.Species).HasMaxLength(RescueAlert.MaxSpeciesLength).IsRequired();
        builder.Property(a => a.Urgency).HasEnumNameConversion();
        builder.Property(a => a.Status).HasEnumNameConversion();
        builder.Property(a => a.ConditionSummary).HasMaxLength(RescueAlert.MaxConditionLength).IsRequired();
        builder.Property(a => a.Description).HasMaxLength(RescueAlert.MaxDescriptionLength).IsRequired();
        builder.Property(a => a.City).HasMaxLength(RescueAlert.MaxCityLength).IsRequired();
        builder.Property(a => a.Barangay).HasMaxLength(RescueAlert.MaxBarangayLength);
        builder.Property(a => a.Landmark).HasMaxLength(RescueAlert.MaxLandmarkLength).IsRequired();
        builder.Property(a => a.PhotoUrl).HasMaxLength(RescueAlert.MaxPhotoUrlLength);
        builder.Property(a => a.ReporterName).HasMaxLength(RescueAlert.MaxReporterNameLength);
        builder.Property(a => a.GuardianContact).HasMaxLength(RescueAlert.MaxGuardianContactLength);
        builder.Property(a => a.ResolutionNotes).HasMaxLength(RescueAlert.MaxResolutionNotesLength);

        builder.Property(a => a.ReportedByUserId).HasMaxLength(450);
        builder.Property(a => a.ClaimedByUserId).HasMaxLength(450);

        // Two optional paths to AspNetUsers: use Restrict so SQL Server does not reject multiple cascade paths.
        builder.HasOne(a => a.ReportedByUser)
            .WithMany()
            .HasForeignKey(a => a.ReportedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.ClaimedByUser)
            .WithMany()
            .HasForeignKey(a => a.ClaimedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => new { a.Status, a.CreatedAt });
        builder.HasIndex(a => a.City);
    }
}
