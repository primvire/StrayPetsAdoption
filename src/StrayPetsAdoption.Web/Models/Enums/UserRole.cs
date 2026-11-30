namespace StrayPetsAdoption.Web.Models.Enums;

/// <summary>
/// Account types a person may choose when registering. Admin is deliberately not a
/// member, so it can never be selected through registration.
/// </summary>
public enum UserRole
{
    Adopter = 1,
    Rescuer = 2,
    Shelter = 3,
}
