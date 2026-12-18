using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Services.HappyTails;

namespace StrayPetsAdoption.Web.ViewComponents;

/// <summary>Published Happy Tails of the pets a rescuer or shelter listed, for their public profile.</summary>
public class RescuerHappyTailsViewComponent(IHappyTailService stories, TimeProvider timeProvider) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(string rescuerId)
    {
        var cards = await stories.ForRescuerAsync(rescuerId);
        return cards.Count == 0 ? Content(string.Empty) : View((cards, PhilippineTime.Today(timeProvider)));
    }
}
