using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Services.Documents;
using StrayPetsAdoption.Web.Services.Photos;

namespace StrayPetsAdoption.Web.Hosting;

/// <summary>Prepares a new or updated deployment before it serves requests.</summary>
public static class StartupExtensions
{
    private const string MigrateOnStartupKey = "Database:MigrateOnStartup";

    /// <summary>
    /// Keeps the keys behind login cookies and forms in a fixed folder in Production, because shared IIS hosting
    /// may otherwise lose them, and sign everyone out, whenever the app restarts.
    /// </summary>
    public static void AddPersistentDataProtection(this WebApplicationBuilder builder)
    {
        if (builder.Environment.IsProduction())
        {
            var folder = Path.Combine(builder.Environment.ContentRootPath, "App_Data", "DataProtectionKeys");
            builder.Services.AddDataProtection()
                .SetApplicationName("StrayPetsAdoption")
                .PersistKeysToFileSystem(new DirectoryInfo(folder));
        }
    }

    /// <summary>Creates wwwroot/uploads/pets and App_Data/VerificationDocs when missing.</summary>
    public static void EnsureStorageFolders(this WebApplication app)
    {
        Directory.CreateDirectory(LocalPhotoStorage.FolderIn(app.Environment));
        Directory.CreateDirectory(LocalVerificationDocumentStorage.FolderIn(app.Environment));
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
