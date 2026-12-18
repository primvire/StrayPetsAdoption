using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Data.Configurations;

public class AccountReportConfiguration : IEntityTypeConfiguration<AccountReport>
{
    public void Configure(EntityTypeBuilder<AccountReport> builder)
    {
        builder.ToTable("AccountReports");

        builder.Property(r => r.Details).HasMaxLength(AccountReport.MaxDetailsLength);
        builder.Property(r => r.ResolutionNote).HasMaxLength(AccountReport.MaxResolutionNoteLength);

        builder.HasOne(r => r.Reporter)
            .WithMany()
            .HasForeignKey(r => r.ReporterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.ReportedUser)
            .WithMany()
            .HasForeignKey(r => r.ReportedUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.ReviewedByAdmin)
            .WithMany()
            .HasForeignKey(r => r.ReviewedByAdminId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.Status, r.CreatedAt });
        builder.HasIndex(r => new { r.ReporterId, r.ReportedUserId, r.Status });
    }
}
