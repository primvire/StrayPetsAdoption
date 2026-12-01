using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Data.Configurations;

public class EmailVerificationCodeConfiguration : IEntityTypeConfiguration<EmailVerificationCode>
{
    public void Configure(EntityTypeBuilder<EmailVerificationCode> builder)
    {
        builder.ToTable("EmailVerificationCodes", table =>
            table.HasEnumCheck<VerificationPurpose>("EmailVerificationCodes", nameof(EmailVerificationCode.Purpose)));

        builder.Property(c => c.CodeHash).HasMaxLength(256);
        builder.Property(c => c.Purpose).HasEnumNameConversion();

        builder.HasIndex(c => new { c.UserId, c.Purpose, c.IsUsed });

        // At most one live code per user and purpose.
        builder.HasIndex(c => new { c.UserId, c.Purpose }, "UX_EmailVerificationCodes_User_Purpose_Unused")
            .IsUnique()
            .HasFilter("\"IsUsed\" = FALSE");

        // Codes are meaningless without their user.
        builder.HasOne(c => c.User)
            .WithMany(u => u.VerificationCodes)
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
