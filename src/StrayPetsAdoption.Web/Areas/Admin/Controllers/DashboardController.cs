using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Services.Dashboards;

namespace StrayPetsAdoption.Web.Areas.Admin.Controllers;

/// <summary>Status cards linking to the queues that need an administrator.</summary>
public class DashboardController(IDashboardService dashboards) : AdminController
{
    [HttpGet]
    public async Task<IActionResult> Index() => View(await dashboards.ForAdminAsync());
}
