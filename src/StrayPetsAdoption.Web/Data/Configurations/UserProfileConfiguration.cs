using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Profiles;

namespace StrayPetsAdoption.Web.Data.Configurations;

public class UserProfileConfiguration : IEntityTypeConfiguration<UserProfile>
{
    public void Configure(EntityTypeBuilder<UserProfile> builder)
    {
        builder.ToTable("UserProfiles");
        builder.HasKey(p => p.UserId);

        builder.Property(p => p.Bio).HasMaxLength(ProfileLimits.Bio);
        builder.Property(p => p.AvatarUrl).HasMaxLength(500);
        builder.Property(p => p.Region).HasMaxLength(100);
        builder.Property(p => p.Province).HasMaxLength(100);
        builder.Property(p => p.CityOrMunicipality).HasMaxLength(ProfileLimits.City);
        builder.Property(p => p.Barangay).HasMaxLength(150);
        builder.Property(p => p.StreetAddress).HasMaxLength(200);
        builder.Property(p => p.PostalCode).HasMaxLength(4).IsFixedLength();
        builder.Property(p => p.ContactNumber).HasMaxLength(30);
        builder.Property(p => p.ServiceArea).HasMaxLength(ProfileLimits.ServiceArea);
        builder.Property(p => p.FacebookUrl).HasMaxLength(ProfileLimits.Url);
        builder.Property(p => p.InstagramUrl).HasMaxLength(ProfileLimits.Url);
        builder.Property(p => p.TikTokUrl).HasMaxLength(ProfileLimits.Url);
        builder.Property(p => p.WebsiteUrl).HasMaxLength(ProfileLimits.Url);

        // The only foreign key on this table, so a cascade cannot form multiple paths. Accounts are suspended,
        // not deleted, but a deleted account must not leave its public profile behind.
        builder.HasOne(p => p.User)
            .WithOne(u => u.Profile)
            .HasForeignKey<UserProfile>(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
