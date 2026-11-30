using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Services.Moderation;

/// <param name="ModerationNote">Shown to the listing's owner only while the listing is removed.</param>
public record ListingEdit(PetDetails Details, string? ModerationNote, bool RemovePhoto);
