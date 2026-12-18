using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Data.Configurations;

public class UserReviewConfiguration : IEntityTypeConfiguration<UserReview>
{
    public void Configure(EntityTypeBuilder<UserReview> builder)
    {
        builder.ToTable("UserReviews");

        builder.Property(r => r.Comment).HasMaxLength(UserReview.MaxCommentLength);

        builder.HasOne(r => r.Reviewer)
            .WithMany()
            .HasForeignKey(r => r.ReviewerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.ReviewedUser)
            .WithMany()
            .HasForeignKey(r => r.ReviewedUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.ReviewerId, r.ReviewedUserId }).IsUnique();
        builder.HasIndex(r => new { r.ReviewedUserId, r.CreatedAt });
    }
}
