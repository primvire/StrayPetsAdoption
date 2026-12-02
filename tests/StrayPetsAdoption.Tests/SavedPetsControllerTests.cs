using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Controllers;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.SavedPets;

namespace StrayPetsAdoption.Tests;

/// <summary>
/// The JSON contract between saved-pets.js and SavedPetsController: the shapes the script reads, serialized the
/// way ASP.NET Core sends them, and Undo sending the removed saves back unchanged.
/// </summary>
public class SavedPetsControllerTests : IDisposable
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Remove_answers_json_with_the_removed_saves_and_the_new_count()
    {
        var (adopter, pet, other) = await TwoSavesAsync();

        await using var db = _database.CreateContext();
        var result = await Controller(db, adopter, json: true).Remove([pet], returnUrl: "/SavedPets");

        using var body = Serialize(result);
        var root = body.RootElement;
        Assert.Equal(1, root.GetProperty("count").GetInt32());
        var removed = Assert.Single(root.GetProperty("removed").EnumerateArray());
        Assert.Equal(pet, removed.GetProperty("petId").GetInt32());
        Assert.Equal((int)SavedPetTag.TopChoice, removed.GetProperty("tag").GetInt32());
        Assert.Equal("Call on Friday", removed.GetProperty("note").GetString());
        Assert.True(removed.TryGetProperty("savedAt", out _));
        Assert.Equal([other], await SavedPetIdsAsync(adopter));
    }

    [Fact]
    public async Task Undo_accepts_the_removed_saves_exactly_as_remove_sent_them()
    {
        var (adopter, pet, _) = await TwoSavesAsync();
        string sent;
        await using (var db = _database.CreateContext())
        {
            using var body = Serialize(await Controller(db, adopter, json: true).Remove([pet], returnUrl: null));
            sent = body.RootElement.GetProperty("removed").GetRawText();
        }

        // The model binder reads the request body with the same web defaults.
        var snapshots = JsonSerializer.Deserialize<SavedSnapshot[]>(sent, Web)!;
        await using (var db = _database.CreateContext())
        {
            using var answer = Serialize(await Controller(db, adopter, json: true).Restore(snapshots));
            Assert.Equal(1, answer.RootElement.GetProperty("restored").GetInt32());
            Assert.Equal(2, answer.RootElement.GetProperty("count").GetInt32());
        }

        await using var context = _database.CreateContext();
        var restored = await context.SavedPets.SingleAsync(s => s.UserId == adopter && s.PetId == pet);
        Assert.Equal((SavedPetTag.TopChoice, "Call on Friday"), (restored.Tag, restored.Note));
    }

    [Fact]
    public async Task Clear_adopted_answers_the_same_shape()
    {
        var (adopter, pet, _) = await TwoSavesAsync();
        await using (var db = _database.CreateContext())
        {
            (await db.Pets.SingleAsync(p => p.Id == pet)).MarkAdopted();
            await db.SaveChangesAsync();
        }

        await using var context = _database.CreateContext();
        using var body = Serialize(await Controller(context, adopter, json: true).ClearAdopted(returnUrl: null));

        Assert.Equal(pet, Assert.Single(body.RootElement.GetProperty("removed").EnumerateArray()).GetProperty("petId").GetInt32());
        Assert.Equal(1, body.RootElement.GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task Without_json_remove_goes_back_with_a_message()
    {
        var (adopter, pet, _) = await TwoSavesAsync();

        await using var db = _database.CreateContext();
        var controller = Controller(db, adopter, json: false);
        var result = await controller.Remove([pet], returnUrl: "/SavedPets?tag=TopChoice");

        Assert.Equal("/SavedPets?tag=TopChoice", Assert.IsType<LocalRedirectResult>(result).Url);
        Assert.Equal("Removed 1 pet from your saved pets.", controller.TempData["StatusMessage"]);
    }

    [Fact]
    public async Task Saving_answers_the_state_and_count_the_heart_reads()
    {
        var adopter = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        var pet = (await _database.AddPetAsync(await _database.AddUserAsync(UserRole.Rescuer))).Id;

        await using var db = _database.CreateContext();
        using var saved = Serialize(await Controller(db, adopter, json: true).Set(pet, save: true, returnUrl: null));
        Assert.Equal((true, 1), (saved.RootElement.GetProperty("saved").GetBoolean(), saved.RootElement.GetProperty("count").GetInt32()));

        var refused = await Controller(db, adopter, json: true).Set(999, save: true, returnUrl: null);
        var status = Assert.IsType<ObjectResult>(refused);
        Assert.Equal(404, status.StatusCode);
        using var error = JsonDocument.Parse(JsonSerializer.Serialize(status.Value, Web));
        Assert.Equal("This pet is no longer listed.", error.RootElement.GetProperty("error").GetString());
    }

    private SavedPetsController Controller(ApplicationDbContext db, string userId, bool json)
    {
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId)], "Test")),
        };
        if (json)
        {
            http.Request.Headers.Accept = "application/json";
        }

        var controller = new SavedPetsController(
            new SavedPetService(db, _database.Clock), Options.Create(new SiteOptions()), _database.Clock)
        {
            ControllerContext = new ControllerContext(new ActionContext(http, new RouteData(), new ControllerActionDescriptor())),
            TempData = new TempDataDictionary(http, new NullTempDataProvider()),
        };
        controller.Url = new LocalOnlyUrlHelper(controller.ControllerContext);
        return controller;
    }

    /// <summary>The JSON exactly as the browser receives it.</summary>
    private static JsonDocument Serialize(IActionResult result) =>
        JsonDocument.Parse(JsonSerializer.Serialize(Assert.IsType<JsonResult>(result).Value, Web));

    private async Task<(string Adopter, int Pet, int Other)> TwoSavesAsync()
    {
        var adopter = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = (await _database.AddPetAsync(rescuer, "Mingming")).Id;
        var other = (await _database.AddPetAsync(rescuer, "Muning")).Id;
        await using var db = _database.CreateContext();
        var service = new SavedPetService(db, _database.Clock);
        await service.SetAsync(adopter, pet, true);
        await service.SetAsync(adopter, other, true);
        await service.SetTagAsync(adopter, pet, SavedPetTag.TopChoice);
        await service.SetNoteAsync(adopter, pet, "Call on Friday");
        return (adopter, pet, other);
    }

    private async Task<List<int>> SavedPetIdsAsync(string userId)
    {
        await using var db = _database.CreateContext();
        return await db.SavedPets.Where(s => s.UserId == userId).Select(s => s.PetId).ToListAsync();
    }

    public void Dispose() => _database.Dispose();

    private sealed class NullTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();

        public void SaveTempData(HttpContext context, IDictionary<string, object> values)
        {
        }
    }

    /// <summary>Only what the controller asks: whether an address is on this site.</summary>
    private sealed class LocalOnlyUrlHelper(ActionContext context) : UrlHelperBase(context)
    {
        public override string? Action(UrlActionContext actionContext) => "/SavedPets";

        public override string? RouteUrl(UrlRouteContext routeContext) => "/SavedPets";
    }
}
