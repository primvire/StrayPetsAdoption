using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Data.Configurations;

public class HappyTailStoryConfiguration : IEntityTypeConfiguration<HappyTailStory>
{
    public void Configure(EntityTypeBuilder<HappyTailStory> builder)
    {
        builder.ToTable("HappyTailStories");
        builder.Property(s => s.Title).HasMaxLength(HappyTailStory.MaxTitleLength);
        builder.Property(s => s.StoryBody).HasMaxLength(HappyTailStory.MaxBodyLength);
        builder.Property(s => s.AfterPhotoUrl).HasMaxLength(300);
        builder.Property(s => s.ModerationNote).HasMaxLength(HappyTailStory.MaxNoteLength);
        builder.Property(s => s.ReviewedByAdminId).HasMaxLength(450);
        builder.Ignore(s => s.Status);

        // One story per approved adoption.
        builder.HasIndex(s => s.AdoptionApplicationId).IsUnique();

        // The database also allows only one "Story of the Week".
        builder.HasIndex(s => s.IsFeatured).IsUnique().HasFilter("[IsFeatured] = 1");
        builder.HasIndex(s => new { s.IsApprovedForPublic, s.ReviewedAt });
        builder.HasIndex(s => s.PetId);
        builder.HasIndex(s => s.SubmittedByUserId);

        // All Restrict: three paths lead back to AspNetUsers, and stories outlive nothing they point to.
        builder.HasOne(s => s.Application)
            .WithOne(a => a.HappyTail)
            .HasForeignKey<HappyTailStory>(s => s.AdoptionApplicationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Pet).WithMany().HasForeignKey(s => s.PetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.SubmittedBy).WithMany().HasForeignKey(s => s.SubmittedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
