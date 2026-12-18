using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Data.Configurations;

public class PetConfiguration : IEntityTypeConfiguration<Pet>
{
    public void Configure(EntityTypeBuilder<Pet> builder)
    {
        builder.ToTable("Pets", table =>
        {
            table.HasEnumCheck<PetSpecies>("Pets", nameof(Pet.Species));
            table.HasEnumCheck<PetSex>("Pets", nameof(Pet.Sex));
            table.HasEnumCheck<PetSize>("Pets", nameof(Pet.Size));
            table.HasEnumCheck<PetStatus>("Pets", nameof(Pet.Status));
            table.HasEnumCheck<VaccinationStatus>("Pets", nameof(Pet.VaccinationStatus));
            table.HasEnumCheck<FivFelvStatus>("Pets", nameof(Pet.FivFelvStatus));
            table.HasEnumCheck<PetAgeGroup>("Pets", nameof(Pet.AgeGroup));
            table.HasEnumCheck<AgeInformation>("Pets", nameof(Pet.AgeInformation));
            table.HasEnumCheck<ListingStatus>("Pets", nameof(Pet.ListingStatus));
            table.HasCheckConstraint("CK_Pets_AgeMonths", "[AgeMonths] >= 0");

            // An unknown age has no months to show.
            table.HasCheckConstraint("CK_Pets_UnknownAgeHasNoMonths", "[AgeInformation] <> N'Unknown' OR [AgeMonths] IS NULL");
        });

        // Removed listings disappear from every query unless it opts out with IncludingRemovedPets().
        builder.HasQueryFilter(QueryFilters.HideRemovedPets, p => !p.IsRemovedByAdmin);

        builder.Property(p => p.Name).HasMaxLength(100);
        builder.Property(p => p.Species).HasEnumNameConversion();
        builder.Property(p => p.Breed).HasMaxLength(100);
        builder.Property(p => p.Sex).HasEnumNameConversion();
        builder.Property(p => p.Size).HasEnumNameConversion();
        builder.Property(p => p.HealthStatus).HasMaxLength(250);
        builder.Property(p => p.Story).HasMaxLength(4000);
        builder.Property(p => p.Location).HasMaxLength(200);
        builder.Property(p => p.Region).HasMaxLength(100);
        builder.Property(p => p.Province).HasMaxLength(100);
        builder.Property(p => p.CityOrMunicipality).HasMaxLength(100);
        builder.Property(p => p.PhotoUrl).HasMaxLength(500);
        builder.Property(p => p.Status).HasEnumNameConversion();
        builder.Property(p => p.ModerationNote).HasMaxLength(1000);

        builder.Property(p => p.VaccinationStatus).HasEnumNameConversion().HasDefaultValue(VaccinationStatus.Unknown).HasSentinel((VaccinationStatus)(-1));
        builder.Property(p => p.FivFelvStatus).HasEnumNameConversion().HasDefaultValue(FivFelvStatus.NotTested).HasSentinel((FivFelvStatus)(-1));
        builder.Property(p => p.MedicalNotes).HasMaxLength(1000);

        // The defaults fill in listings from before age groups and review; the sentinels make EF always send the value.
        builder.Property(p => p.AgeGroup).HasEnumNameConversion().HasDefaultValue(PetAgeGroup.Unknown).HasSentinel((PetAgeGroup)(-1));
        builder.Property(p => p.AgeInformation).HasEnumNameConversion().HasDefaultValue(AgeInformation.Known).HasSentinel((AgeInformation)0);
        builder.Property(p => p.ListingStatus).HasEnumNameConversion().HasDefaultValue(ListingStatus.Approved).HasSentinel((ListingStatus)0);
        builder.Property(p => p.RejectionReason).HasMaxLength(500);
        builder.Property(p => p.ListingReviewedById).HasMaxLength(450);

        // Supports the browse gallery and its filters.
        builder.HasIndex(p => new { p.IsRemovedByAdmin, p.Status, p.CreatedAt });
        builder.HasIndex(p => p.Species);
        builder.HasIndex(p => new { p.ListingStatus, p.SubmittedForReviewAt });
        builder.HasIndex(p => p.Location);

        // Listings must not vanish when an account is deleted; accounts are suspended instead.
        builder.HasOne(p => p.Rescuer)
            .WithMany(u => u.Pets)
            .HasForeignKey(p => p.RescuerId)
            .OnDelete(DeleteBehavior.Restrict);

        // Photos belong to their pet: the only foreign key on PetPhotos, so the cascade has a single path.
        builder.HasMany(p => p.Photos)
            .WithOne()
            .HasForeignKey(photo => photo.PetId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Photos).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public class PetPhotoConfiguration : IEntityTypeConfiguration<PetPhoto>
{
    public void Configure(EntityTypeBuilder<PetPhoto> builder)
    {
        builder.ToTable("PetPhotos");
        builder.Property(p => p.PhotoUrl).HasMaxLength(500);
        builder.Property(p => p.Caption).HasMaxLength(PetPhoto.MaxCaptionLength);
        builder.HasIndex(p => new { p.PetId, p.DisplayOrder });
    }
}
