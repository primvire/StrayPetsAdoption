using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Identity;

/// <summary>Adds the first name and verified badge so the navbar can show them without another query.</summary>
public class ApplicationUserClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(AppClaimTypes.FirstName, AppClaimTypes.FirstNameOf(user.FullName)));
        if (user.VerifiedBadge is { } badge)
        {
            identity.AddClaim(new Claim(AppClaimTypes.VerifiedBadge, badge));
        }

        return identity;
    }
}
