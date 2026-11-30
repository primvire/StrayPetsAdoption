using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Data.Configurations;

public class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.ToTable("AspNetUsers", table =>
            table.HasEnumCheck<UserRole>("AspNetUsers", nameof(ApplicationUser.Role)));

        builder.Property(u => u.FullName).HasMaxLength(150);
        builder.Property(u => u.Role).HasEnumNameConversion();
        builder.Property(u => u.SuspensionReason).HasMaxLength(500);

        builder.HasIndex(u => u.IsSuspended);
    }
}
