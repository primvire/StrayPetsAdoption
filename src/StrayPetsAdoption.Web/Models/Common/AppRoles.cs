using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Models.Common;

/// <summary>ASP.NET Core Identity role names, the source of truth for authorization.</summary>
public static class AppRoles
{
    public const string Adopter = nameof(UserRole.Adopter);
    public const string Rescuer = nameof(UserRole.Rescuer);
    public const string Shelter = nameof(UserRole.Shelter);
    public const string Admin = "Admin";

    /// <summary>Roles that list and manage pets.</summary>
    public const string PetManagers = Rescuer + "," + Shelter;

    /// <summary>Roles whose identity must be verified.</summary>
    public const string Members = Adopter + "," + PetManagers;

    public static IReadOnlyList<string> All { get; } = [Adopter, Rescuer, Shelter, Admin];
}
