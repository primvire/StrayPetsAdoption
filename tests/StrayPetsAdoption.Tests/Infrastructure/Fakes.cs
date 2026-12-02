using Microsoft.AspNetCore.Http;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Photos;

namespace StrayPetsAdoption.Tests.Infrastructure;

/// <summary>The tests change listings without new photos, so storing one would be a test error.</summary>
public class NoPhotoStorage : IPhotoStorage
{
    public Task<PhotoSaveResult> SaveAsync(IFormFile file, PhotoCategory category) =>
        throw new InvalidOperationException("No photo is expected in this test.");

    public void Delete(string? url)
    {
    }
}

public static class Samples
{
    public static ApplicationDetails Application { get; } =
        new("We have a fenced yard.", "House with a yard", OtherPets: null, "09171234567");
}
