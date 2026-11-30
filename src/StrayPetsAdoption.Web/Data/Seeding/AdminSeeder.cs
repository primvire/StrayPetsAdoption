using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Data.Seeding;

/// <summary>Creates the administrator when configured. Never changes an existing account's password.</summary>
public class AdminSeeder(
    UserManager<ApplicationUser> userManager,
    IOptions<AdminSeedOptions> options,
    ILogger<AdminSeeder> logger) : IDataSeeder
{
    public async Task SeedAsync()
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.Email) || string.IsNullOrWhiteSpace(settings.Password))
        {
            logger.LogWarning("Admin seeding skipped: AdminSeed:Email and AdminSeed:Password are not configured.");
            return;
        }

        var admin = await userManager.FindByEmailAsync(settings.Email);
        if (admin is { Role: not null })
        {
            // A self-registered account must not be promoted just because its email matches.
            logger.LogError("Admin seeding skipped: the configured email already belongs to a registered account.");
            return;
        }

        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = settings.Email,
                Email = settings.Email,
                EmailConfirmed = true,
                FullName = settings.FullName,
            };
            (await userManager.CreateAsync(admin, settings.Password)).ThrowIfFailed("create the administrator");
            logger.LogInformation("Administrator account created.");
        }

        if (!await userManager.IsInRoleAsync(admin, AppRoles.Admin))
        {
            (await userManager.AddToRoleAsync(admin, AppRoles.Admin)).ThrowIfFailed("assign the Admin role");
        }
    }
}
