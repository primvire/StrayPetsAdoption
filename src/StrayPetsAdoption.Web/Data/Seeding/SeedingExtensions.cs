using Microsoft.AspNetCore.Identity;

namespace StrayPetsAdoption.Web.Data.Seeding;

public static class SeedingExtensions
{
    /// <summary>Registers seeders in execution order: roles must exist before the administrator.</summary>
    public static IServiceCollection AddDataSeeding(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AdminSeedOptions>(configuration.GetSection(AdminSeedOptions.SectionName));
        services.AddScoped<IDataSeeder, RoleSeeder>();
        services.AddScoped<IDataSeeder, AdminSeeder>();
        return services;
    }

    public static async Task SeedDataAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        foreach (var seeder in scope.ServiceProvider.GetServices<IDataSeeder>())
        {
            await seeder.SeedAsync();
        }
    }

    internal static void ThrowIfFailed(this IdentityResult result, string action)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Seeding could not {action}: {errors}");
        }
    }
}
