using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Models;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Services.SavedPets;
using StrayPetsAdoption.Web.ViewModels.SavedPets;

namespace StrayPetsAdoption.Web.Controllers;

public class HomeController(IPetCatalogService catalog, ISavedPetService saved) : Controller
{
    // The newest open listings, for the carousel on the butter band; Browse has the rest.
    private const int LatestCount = 10;
    private const int SavedStripCount = 8;

    [HttpGet("/")]
    public async Task<IActionResult> Index()
    {
        var latest = await catalog.LatestAsync(LatestCount);
        var userId = User.GetUserId();
        var savedStrip = userId is not null && !User.IsInRole(AppRoles.Admin)
            ? await saved.RecentAsync(userId, SavedStripCount)
            : [];
        var hearts = await HeartContext.LoadAsync(saved, User, latest.Concat(savedStrip).Select(p => p.Id));
        var activeCities = await catalog.ActiveCitiesAsync();
        var viewerLocation = userId is not null && !User.IsInRole(AppRoles.Admin)
            ? await catalog.ViewerLocationAsync(userId)
            : null;
        return View(new HomeViewModel(latest, savedStrip, userId is null ? 0 : await saved.CountAsync(userId), hearts, activeCities, viewerLocation));
    }

    [HttpGet("/privacy")]
    public IActionResult Privacy()
    {
        return View();
    }

    [HttpGet("/terms")]
    public IActionResult Terms()
    {
        return View();
    }

    [HttpGet("/how-to-adopt")]
    public IActionResult HowToAdopt() => View();

    [HttpGet("/about")]
    public IActionResult About() => View();

    [HttpGet("/play")]
    public IActionResult Play() => View();

    /// <summary>
    /// Unhandled errors (no <paramref name="id"/>) and error status codes, re-executed from any method. Antiforgery
    /// is skipped because a failed form post is re-executed here too.
    /// </summary>
    [Route("/error/{id:int?}")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    [IgnoreAntiforgeryToken]
    public IActionResult Error(int? id)
    {
        if (id is null or < 400 or > 599)
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        // Opened directly, the page still answers with the status it describes.
        Response.StatusCode = id.Value;
        return View("StatusCode", StatusCodeViewModel.For(id.Value));
    }
}
