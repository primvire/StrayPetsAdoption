using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Data.Configurations;

public class ModerationLogConfiguration : IEntityTypeConfiguration<ModerationLog>
{
    public void Configure(EntityTypeBuilder<ModerationLog> builder)
    {
        builder.ToTable("ModerationLogs", table =>
            table.HasEnumCheck<ModerationAction>("ModerationLogs", nameof(ModerationLog.Action)));

        builder.Property(l => l.Action).HasEnumNameConversion();
        builder.Property(l => l.Reason).HasMaxLength(500);

        // The audit log pages newest first, overall or for one action: these let the database seek to a page
        // instead of sorting the whole table.
        builder.HasIndex(l => new { l.CreatedAt, l.Id }).IsDescending(true, true);
        builder.HasIndex(l => new { l.Action, l.CreatedAt, l.Id }).IsDescending(false, true, true);

        // The audit trail must outlive everything it describes.
        builder.HasOne(l => l.Admin).WithMany()
            .HasForeignKey(l => l.AdminId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(l => l.TargetUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Pet>().WithMany()
            .HasForeignKey(l => l.PetId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
