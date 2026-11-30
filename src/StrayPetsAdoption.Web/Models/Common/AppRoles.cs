using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Models.Common;

/// <summary>ASP.NET Core Identity role names, the source of truth for authorization.</summary>
public static class AppRoles
{
    public const string Adopter = nameof(UserRole.Adopter);
    public const string RescuerShelter = nameof(UserRole.RescuerShelter);
    public const string Admin = "Admin";

    public static IReadOnlyList<string> All { get; } = [Adopter, RescuerShelter, Admin];
}
