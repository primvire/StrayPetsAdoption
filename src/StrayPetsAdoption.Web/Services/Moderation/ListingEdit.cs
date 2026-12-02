using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Services.Moderation;

/// <param name="ModerationNote">Shown to the listing's owner only while the listing is removed.</param>
/// <param name="RemovePhotoIds">Photos to delete; administrators may delete every photo.</param>
/// <param name="RowVersion">The listing's version when the form was opened.</param>
public record ListingEdit(PetDetails Details, string? ModerationNote, IReadOnlyList<int> RemovePhotoIds, byte[] RowVersion);
