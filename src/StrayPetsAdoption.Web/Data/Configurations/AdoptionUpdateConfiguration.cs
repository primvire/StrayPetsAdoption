using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Data.Configurations;

public class AdoptionUpdateConfiguration : IEntityTypeConfiguration<AdoptionUpdate>
{
    public void Configure(EntityTypeBuilder<AdoptionUpdate> builder)
    {
        builder.ToTable("AdoptionUpdates", table =>
            table.HasEnumCheck<AdoptionMilestone>("AdoptionUpdates", nameof(AdoptionUpdate.Milestone)));

        builder.Property(u => u.Milestone).HasEnumNameConversion();
        builder.Property(u => u.Note).HasMaxLength(AdoptionUpdate.MaxNoteLength);
        builder.Property(u => u.PhotoUrl).HasMaxLength(500);

        builder.HasIndex(u => new { u.ConversationId, u.CreatedAt });

        // Keep Author delete restricted to avoid SQL Server multiple cascade paths.
        builder.HasOne(u => u.Author).WithMany().HasForeignKey(u => u.AuthorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(u => u.Conversation).WithMany().HasForeignKey(u => u.ConversationId).OnDelete(DeleteBehavior.Cascade);
    }
}
