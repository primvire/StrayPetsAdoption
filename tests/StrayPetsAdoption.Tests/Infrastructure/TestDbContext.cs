using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Tests.Infrastructure;

/// <summary>
/// The application's model on SQLite. Only what SQLite cannot express is adapted: SQL Server's N'' literals,
/// DateTimeOffset ordering and rowversion. Filtered unique indexes, check constraints and query filters are kept.
/// </summary>
public class TestDbContext(DbContextOptions<ApplicationDbContext> options) : ApplicationDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            foreach (var index in entityType.GetIndexes().Where(i => i.GetFilter() is not null))
            {
                index.SetFilter(WithoutUnicodePrefix(index.GetFilter()!));
            }

            foreach (var check in entityType.GetCheckConstraints().ToList())
            {
                entityType.RemoveCheckConstraint(check.ModelName);
                entityType.AddCheckConstraint(check.ModelName, WithoutUnicodePrefix(check.Sql));
            }

            // SQLite cannot compare or sort DateTimeOffset; the binary form keeps UTC values in order.
            foreach (var property in entityType.GetProperties()
                .Where(p => p.ClrType == typeof(DateTimeOffset) || p.ClrType == typeof(DateTimeOffset?)))
            {
                property.SetValueConverter(new DateTimeOffsetToBinaryConverter());
            }
        }

        // SQLite has no rowversion; SaveChanges below plays SQL Server's part.
        builder.Entity<Pet>().Property(p => p.RowVersion).ValueGeneratedNever();
        builder.Entity<HappyTailStory>().Property(s => s.RowVersion).ValueGeneratedNever();
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampRowVersions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampRowVersions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>Like SQL Server, every insert or update gets a new version; the old one stays the concurrency check.</summary>
    private void StampRowVersions()
    {
        ChangeTracker.DetectChanges();
        foreach (var entry in ChangeTracker.Entries().Where(e => e.Entity is Pet or HappyTailStory && e.State is EntityState.Added or EntityState.Modified))
        {
            entry.Property(nameof(Pet.RowVersion)).CurrentValue = RandomNumberGenerator.GetBytes(8);
        }
    }

    private static string WithoutUnicodePrefix(string sql) => sql.Replace("N'", "'");
}
