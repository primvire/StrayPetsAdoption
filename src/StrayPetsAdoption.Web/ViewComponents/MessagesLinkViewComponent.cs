using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Controllers;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Services.Chat;

namespace StrayPetsAdoption.Web.ViewComponents;

/// <summary>The navbar's Messages link with the member's unread count. Administrators have no inbox.</summary>
public class MessagesLinkViewComponent(IChatService chat) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        if (UserClaimsPrincipal.Identity?.IsAuthenticated != true || UserClaimsPrincipal.IsInRole(AppRoles.Admin))
        {
            return Content(string.Empty);
        }

        return View(await chat.UnreadCountAsync(UserClaimsPrincipal.GetUserId()!));
    }
}
