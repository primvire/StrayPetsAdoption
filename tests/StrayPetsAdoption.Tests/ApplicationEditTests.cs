using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Controllers;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Tests;

/// <summary>Editing submitted adoption applications while pending, and disabling edits once decided.</summary>
public class ApplicationEditTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Adopter_can_edit_pending_application_and_save_updated_address_to_profile()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        var otherAdopter = await _database.AddUserAsync(UserRole.Adopter);
        var pet = await _database.AddPetAsync(rescuer, "Mochi");

        await using (var db = _database.CreateContext())
        {
            Assert.Equal(ApplyResult.Success, await _database.Applications(db).ApplyAsync(pet.Id, adopter.Id, Samples.Application));
        }

        var applicationId = await _database.GetApplicationIdAsync(pet.Id, adopter.Id);

        // Another adopter cannot load or edit someone else's pending application.
        await using (var db = _database.CreateContext())
        {
            var service = _database.Applications(db);
            Assert.Null(await service.FindForEditAsync(applicationId, otherAdopter.Id));
            Assert.Equal(ApplicationChangeResult.NotFound, await service.UpdateAsync(applicationId, otherAdopter.Id, Samples.Application));
        }

        // Invalid PSGC address is refused without modifying the application.
        var badAddress = new PhilippineAddress("CALABARZON", "Laguna", "Dasmariñas", "Burol I", "123 St", "4114");
        await using (var db = _database.CreateContext())
        {
            var bad = new ApplicationDetails("Updated reason", "Updated home", "1 cat", "09181112222", badAddress);
            Assert.Equal(ApplicationChangeResult.InvalidAddress, await _database.Applications(db).UpdateAsync(applicationId, adopter.Id, bad));
        }

        // Valid update saves normalized PSGC address and updates profile when SaveToProfile is checked.
        var newAddress = new PhilippineAddress("NCR", "Second District", "Quezon City", "Bagumbayan", "Unit 5B, Katipunan Ave", "1110");
        var updated = new ApplicationDetails("We work from home now and have a catio.", "Condo with screened balcony", "One senior cat", "0918 555 0101", newAddress)
        {
            SaveToProfile = true,
        };
        await using (var db = _database.CreateContext())
        {
            Assert.Equal(ApplicationChangeResult.Success, await _database.Applications(db).UpdateAsync(applicationId, adopter.Id, updated));
        }

        await using (var db = _database.CreateContext())
        {
            var saved = await db.AdoptionApplications.SingleAsync(a => a.Id == applicationId);
            Assert.Equal("We work from home now and have a catio.", saved.Reason);
            Assert.Equal("Condo with screened balcony", saved.LivingSituation);
            Assert.Equal("One senior cat", saved.OtherPets);
            Assert.Equal("0918 555 0101", saved.ContactNumber);
            Assert.Equal("NCR (National Capital Region)", saved.Region);
            Assert.Equal("Second District", saved.Province);
            Assert.Equal("Quezon City", saved.CityOrMunicipality);
            Assert.Equal("Bagumbayan", saved.Barangay);
            Assert.Equal("Unit 5B, Katipunan Ave", saved.StreetAddress);
            Assert.Equal("1110", saved.PostalCode);
            Assert.Equal(ApplicationStatus.Pending, saved.Status);

            var profile = await db.UserProfiles.SingleAsync(p => p.UserId == adopter.Id);
            Assert.Equal("Quezon City", profile.CityOrMunicipality);
            Assert.Equal("Bagumbayan", profile.Barangay);
        }
    }

    [Theory]
    [InlineData(ApplicationStatus.Approved)]
    [InlineData(ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.Withdrawn)]
    public async Task Editing_is_disabled_once_application_is_approved_rejected_or_withdrawn(ApplicationStatus finalStatus)
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        var pet = await _database.AddPetAsync(rescuer, "Tala");

        await using (var db = _database.CreateContext())
        {
            Assert.Equal(ApplyResult.Success, await _database.Applications(db).ApplyAsync(pet.Id, adopter.Id, Samples.Application));
        }

        var applicationId = await _database.GetApplicationIdAsync(pet.Id, adopter.Id);
        await using (var db = _database.CreateContext())
        {
            var change = finalStatus switch
            {
                ApplicationStatus.Approved => await _database.Reviews(db).ApproveAsync(applicationId, rescuer.Id),
                ApplicationStatus.Rejected => await _database.Reviews(db).RejectAsync(applicationId, rescuer.Id),
                _ => await _database.Applications(db).WithdrawAsync(applicationId, adopter.Id),
            };
            Assert.Equal(ApplicationChangeResult.Success, change);
        }

        var attempted = new ApplicationDetails("Changed after decision", "New home", null, "09170000000", Samples.Address);
        await using (var db = _database.CreateContext())
        {
            Assert.Equal(ApplicationChangeResult.NotPending, await _database.Applications(db).UpdateAsync(applicationId, adopter.Id, attempted));

            // Controller GET Edit also refuses and redirects back to My Applications with a message.
            var controller = BuildController(db, adopter.Id);
            var actionResult = await controller.Edit(applicationId);
            var redirect = Assert.IsType<RedirectToActionResult>(actionResult);
            Assert.Equal(nameof(AdoptionApplicationsController.Index), redirect.ActionName);
            Assert.Equal("Only pending applications can be edited.", controller.TempData[TempDataKeys.StatusMessage]);

            var persisted = await db.AdoptionApplications.SingleAsync(a => a.Id == applicationId);
            Assert.Equal(Samples.Application.Reason, persisted.Reason);
        }
    }

    private AdoptionApplicationsController BuildController(Web.Data.ApplicationDbContext db, string adopterId)
    {
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, adopterId),
                new Claim(ClaimTypes.Role, AppRoles.Adopter),
            ], "Test")),
        };
        return new AdoptionApplicationsController(_database.Applications(db), new PetCatalogService(db))
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new StubTempDataProvider()),
        };
    }

    public void Dispose() => _database.Dispose();

    private sealed class StubTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();

        public void SaveTempData(HttpContext context, IDictionary<string, object> values)
        {
        }
    }
}
