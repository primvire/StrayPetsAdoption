using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Models;

namespace StrayPetsAdoption.Web.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    public IActionResult Terms()
    {
        return View();
    }

    public IActionResult HowToAdopt() => View();

    public IActionResult About() => View();

    /// <summary>
    /// Unhandled errors (no <paramref name="id"/>) and error status codes, re-executed from any method. Antiforgery
    /// is skipped because a failed form post is re-executed here too.
    /// </summary>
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
