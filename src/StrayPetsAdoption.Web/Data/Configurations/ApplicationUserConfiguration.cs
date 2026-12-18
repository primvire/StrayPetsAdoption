using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Data.Configurations;

public class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.ToTable("AspNetUsers", table =>
        {
            table.HasEnumCheck<UserRole>("AspNetUsers", nameof(ApplicationUser.Role));
            table.HasEnumCheck<IdVerificationStatus>("AspNetUsers", nameof(ApplicationUser.IdVerificationStatus));
            table.HasEnumCheck<ShelterVerificationStatus>("AspNetUsers", nameof(ApplicationUser.ShelterVerificationStatus));
        });

        builder.Property(u => u.FullName).HasMaxLength(250);
        builder.Property(u => u.GivenName).HasMaxLength(PersonName.MaxGivenName);
        builder.Property(u => u.Surname).HasMaxLength(PersonName.MaxSurname);
        builder.Property(u => u.Suffix).HasMaxLength(PersonName.MaxSuffix);
        builder.Property(u => u.Role).HasEnumNameConversion();
        builder.Property(u => u.SuspensionReason).HasMaxLength(500);
        builder.Property(u => u.TermsVersion).HasMaxLength(20);

        builder.Property(u => u.IdVerificationStatus).HasEnumNameConversion();
        builder.Property(u => u.ValidIdFileName).HasMaxLength(100);
        builder.Property(u => u.IdSelfieFileName).HasMaxLength(100);
        builder.Property(u => u.IdRejectionReason).HasMaxLength(500);

        builder.Property(u => u.ShelterVerificationStatus).HasEnumNameConversion();
        builder.Property(u => u.ShelterName).HasMaxLength(150);
        builder.Property(u => u.ShelterCertificateFileName).HasMaxLength(100);
        builder.Property(u => u.ShelterRejectionReason).HasMaxLength(500);
        builder.Property(u => u.PendingEmail).HasMaxLength(256);

        builder.HasIndex(u => u.IsSuspended);
        builder.HasIndex(u => u.IdVerificationStatus);
        builder.HasIndex(u => u.ShelterVerificationStatus);

        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(u => u.IdReviewedByAdminId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(u => u.ShelterReviewedByAdminId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
