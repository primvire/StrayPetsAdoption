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

    /// <summary>Applies pending migrations unless Database:MigrateOnStartup is false.</summary>
    public static async Task MigrateDatabaseAsync(this WebApplication app)
    {
        if (!app.Configuration.GetValue(MigrateOnStartupKey, defaultValue: true))
        {
            return;
        }

        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
    }
}
