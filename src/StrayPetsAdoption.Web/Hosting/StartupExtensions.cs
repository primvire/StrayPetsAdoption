using System.Data.Common;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Services.Documents;
using StrayPetsAdoption.Web.Services.Photos;
using StrayPetsAdoption.Web.Services.Storage;

namespace StrayPetsAdoption.Web.Hosting;

/// <summary>Registers storage and prepares a new or updated deployment before it serves requests.</summary>
public static class StartupExtensions
{
    private const string MigrateOnStartupKey = "Database:MigrateOnStartup";

    /// <summary>Photos, encrypted documents and, in Production, the keys behind cookies and forms.</summary>
    public static void AddFileStorage(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.Configure<StorageOptions>(builder.Configuration.GetSection(StorageOptions.SectionName));
        services.AddSingleton<StoragePaths>();
        services.AddSingleton<IDocumentEncryptor, AesGcmDocumentEncryptor>();
        services.AddSingleton<EncryptionKeyCheck>();
        services.AddSingleton<LegacyStorageImporter>();
        services.AddSingleton<IPhotoSanitizer, SkiaPhotoSanitizer>();
        services.AddSingleton<IPhotoStorage, LocalPhotoStorage>();
        services.AddSingleton<IVerificationDocumentStorage, LocalVerificationDocumentStorage>();

        // Shared IIS hosting may otherwise lose these keys, and sign everyone out, whenever the app restarts.
        if (builder.Environment.IsProduction())
        {
            services.AddDataProtection().SetApplicationName("StrayPetsAdoption");
            services.AddOptions<KeyManagementOptions>().Configure<StoragePaths, ILoggerFactory>((options, paths, loggers) =>
                options.XmlRepository = new FileSystemXmlRepository(new DirectoryInfo(paths.DataProtectionKeys), loggers));
        }
    }

    /// <summary>Creates the storage folders, checks the encryption key and moves files from older versions.</summary>
    public static void PrepareStorage(this WebApplication app)
    {
        app.Services.GetRequiredService<StoragePaths>().EnsureCreated();
        app.Services.GetRequiredService<EncryptionKeyCheck>().Verify();
        app.Services.GetRequiredService<LegacyStorageImporter>().Import();
    }

    /// <summary>
    /// Applies pending migrations unless Database:MigrateOnStartup is false. An up-to-date database is left alone,
    /// so restarts are safe. A database server that is still starting (a SQL Server container deployed beside the
    /// app) is retried for Database:StartupRetrySeconds; after that the app stops and the platform restarts it.
    /// </summary>
    public static async Task MigrateDatabaseAsync(this WebApplication app)
    {
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(StartupExtensions));
        if (!app.Configuration.GetValue(MigrateOnStartupKey, defaultValue: true))
        {
            logger.LogInformation("Database migrations skipped: {Key} is false.", MigrateOnStartupKey);
            return;
        }

        var giveUpAt = DateTimeOffset.UtcNow.AddSeconds(app.Configuration.GetValue(StartupRetrySecondsKey, defaultValue: 60));
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await ApplyPendingMigrationsAsync(app, logger);
                return;
            }
            catch (DbException ex) when (DateTimeOffset.UtcNow + StartupRetryDelay < giveUpAt)
            {
                logger.LogWarning("Database not reachable yet (attempt {Attempt}): {Message} Retrying in {Delay} seconds.",
                    attempt, ex.Message, StartupRetryDelay.TotalSeconds);
                await Task.Delay(StartupRetryDelay);
            }
        }
    }

    private const string StartupRetrySecondsKey = "Database:StartupRetrySeconds";

    private static readonly TimeSpan StartupRetryDelay = TimeSpan.FromSeconds(5);

    private static async Task ApplyPendingMigrationsAsync(WebApplication app, ILogger logger)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database;
        var pending = (await database.GetPendingMigrationsAsync()).ToList();
        if (pending.Count == 0)
        {
            logger.LogInformation("Database is up to date.");
            return;
        }

        logger.LogInformation("Applying {Count} database migrations: {Migrations}.", pending.Count, string.Join(", ", pending));
        await database.MigrateAsync();
    }
}
