using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Data.Configurations;

public class AdoptionConversationConfiguration : IEntityTypeConfiguration<AdoptionConversation>
{
    public void Configure(EntityTypeBuilder<AdoptionConversation> builder)
    {
        builder.ToTable("AdoptionConversations");

        // One conversation per approved application.
        builder.HasIndex(c => c.AdoptionApplicationId).IsUnique();
        builder.HasIndex(c => new { c.AdopterId, c.LastMessageAt });
        builder.HasIndex(c => new { c.RescuerId, c.LastMessageAt });
        builder.HasIndex(c => c.PetId);

        // Four foreign keys that all lead back to AspNetUsers: every one is Restrict, so SQL Server never sees
        // multiple cascade paths, and history survives because nothing here is deleted with its parent.
        builder.HasOne(c => c.Application)
            .WithOne(a => a.Conversation)
            .HasForeignKey<AdoptionConversation>(c => c.AdoptionApplicationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Pet).WithMany().HasForeignKey(c => c.PetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Adopter).WithMany().HasForeignKey(c => c.AdopterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Rescuer).WithMany().HasForeignKey(c => c.RescuerId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(c => c.Messages)
            .WithOne()
            .HasForeignKey(m => m.ConversationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(c => c.Messages).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public class ChatMessageConfiguration : IEntityTypeConfiguration<ChatMessage>
{
    public void Configure(EntityTypeBuilder<ChatMessage> builder)
    {
        builder.ToTable("ChatMessages");
        builder.Property(m => m.Body).HasMaxLength(ChatMessage.MaxBodyLength);
        builder.Property(m => m.ImageUrl).HasMaxLength(300);
        builder.Property(m => m.VideoUrl).HasMaxLength(300);
        builder.Property(m => m.ClientMessageId).HasMaxLength(ChatMessage.MaxClientMessageIdLength);

        builder.HasIndex(m => new { m.ConversationId, m.Id });
        builder.HasIndex(m => new { m.ConversationId, m.IsRead });

        // A retried send carries the same id and is refused by the database, so it is stored once.
        builder.HasIndex(m => new { m.ConversationId, m.ClientMessageId })
            .IsUnique()
            .HasFilter("[ClientMessageId] IS NOT NULL");

        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(m => m.SenderId).OnDelete(DeleteBehavior.Restrict);
    }
}
