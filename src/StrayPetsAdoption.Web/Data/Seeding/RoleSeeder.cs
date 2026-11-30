using Microsoft.AspNetCore.Identity;
using StrayPetsAdoption.Web.Models.Common;

namespace StrayPetsAdoption.Web.Data.Seeding;

public class RoleSeeder(RoleManager<IdentityRole> roleManager) : IDataSeeder
{
    public async Task SeedAsync()
    {
        foreach (var role in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                (await roleManager.CreateAsync(new IdentityRole(role))).ThrowIfFailed($"create role '{role}'");
            }
        }
    }
}
