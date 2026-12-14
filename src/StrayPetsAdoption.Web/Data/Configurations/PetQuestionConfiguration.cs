using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Data.Configurations;

public class PetQuestionConfiguration : IEntityTypeConfiguration<PetQuestion>
{
    public void Configure(EntityTypeBuilder<PetQuestion> builder)
    {
        builder.ToTable("PetQuestions");

        builder.Property(q => q.QuestionText).HasMaxLength(PetQuestion.MaxQuestionLength);
        builder.Property(q => q.AnswerText).HasMaxLength(PetQuestion.MaxAnswerLength);
        builder.Property(q => q.AnsweredById).HasMaxLength(450);

        builder.HasIndex(q => new { q.PetId, q.AskedAt });
        builder.HasIndex(q => q.AskerId);

        // Hide questions alongside administrator-removed listings; restoring brings them back.
        builder.HasQueryFilter(QueryFilters.HideRemovedPets, q => !q.Pet!.IsRemovedByAdmin);

        // Restrict to AspNetUsers to avoid multiple cascade paths on SQL Server.
        builder.HasOne(q => q.Asker).WithMany().HasForeignKey(q => q.AskerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(q => q.Pet).WithMany().HasForeignKey(q => q.PetId).OnDelete(DeleteBehavior.Cascade);
    }
}
