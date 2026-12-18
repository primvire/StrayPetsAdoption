using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Pet> Pets => Set<Pet>();

    public DbSet<AdoptionApplication> AdoptionApplications => Set<AdoptionApplication>();

    public DbSet<EmailVerificationCode> EmailVerificationCodes => Set<EmailVerificationCode>();

    public DbSet<ModerationLog> ModerationLogs => Set<ModerationLog>();

    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();

    public DbSet<AdoptionConversation> AdoptionConversations => Set<AdoptionConversation>();

    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();

    public DbSet<SavedPet> SavedPets => Set<SavedPet>();

    public DbSet<SavedSearchAlert> SavedSearchAlerts => Set<SavedSearchAlert>();

    public DbSet<PetQuestion> PetQuestions => Set<PetQuestion>();

    public DbSet<AdoptionUpdate> AdoptionUpdates => Set<AdoptionUpdate>();

    public DbSet<AccountReport> AccountReports => Set<AccountReport>();

    public DbSet<UserReview> UserReviews => Set<UserReview>();

    public DbSet<HappyTailStory> HappyTailStories => Set<HappyTailStory>();

    public DbSet<RescueAlert> RescueAlerts => Set<RescueAlert>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder); // Must run first: configures the Identity tables.
        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
