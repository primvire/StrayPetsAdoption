using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;

namespace StrayPetsAdoption.E2E.Tests.PageObjects;

public sealed class NavBarComponent(BrowserSession session)
{
    public string? GetWideBarVerifiedBadge()
    {
        var badges = session.Driver.FindElements(By.CssSelector("header.topbar .topbar-end > span.verified-tag"));
        return badges.FirstOrDefault(b => b.Displayed)?.Text.Trim();
    }

    public string? GetAccountMenuVerifiedBadge()
    {
        OpenAccountMenu();
        var badges = session.Driver.FindElements(By.CssSelector("ul.account-menu .verified-tag"));
        var text = badges.FirstOrDefault(b => b.Displayed)?.Text.Trim();
        CloseAccountMenuIfOpen();
        return text;
    }

    public bool HasAnyVerifiedBadgeInHeader()
    {
        if (GetWideBarVerifiedBadge() is not null)
        {
            return true;
        }

        return GetAccountMenuVerifiedBadge() is not null;
    }

    public void OpenAccountMenu()
    {
        var menu = session.Driver.FindElements(By.CssSelector("ul.account-menu")).FirstOrDefault();
        if (menu is not null && menu.Displayed)
        {
            return;
        }

        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (session.Driver is IJavaScriptExecutor js)
            {
                var deadline = DateTime.UtcNow.AddSeconds(5);
                while (DateTime.UtcNow < deadline &&
                       !Equals(js.ExecuteScript("return document.readyState === 'complete' && typeof bootstrap !== 'undefined';"), true))
                {
                    Thread.Sleep(50);
                }
            }

            session.Click(By.CssSelector("button.account-btn"));
            var waitUntil = DateTime.UtcNow.AddSeconds(2);
            while (DateTime.UtcNow < waitUntil)
            {
                menu = session.Driver.FindElements(By.CssSelector("ul.account-menu")).FirstOrDefault();
                if (menu is not null && menu.Displayed)
                {
                    return;
                }

                Thread.Sleep(50);
            }
        }

        session.WaitVisible(By.CssSelector("ul.account-menu"));
    }

    public void CloseAccountMenuIfOpen()
    {
        var menu = session.Driver.FindElements(By.CssSelector("ul.account-menu")).FirstOrDefault();
        if (menu is not null && menu.Displayed)
        {
            session.Click(By.CssSelector("button.account-btn"));
        }
    }

    public void ClickListAPetFromMenu()
    {
        OpenAccountMenu();
        session.Click(By.CssSelector("ul.account-menu a[href*='/MyPets/Create']"));
    }

    public PublicProfilePage OpenMyProfile()
    {
        OpenAccountMenu();
        session.ClickAndWaitForReload(By.XPath("//ul[contains(@class,'account-menu')]//a[normalize-space()='My profile']"));
        session.WaitVisible(By.Id("profile-name"));
        return new PublicProfilePage(session);
    }

    public void Logout()
    {
        var wideLogout = session.Driver.FindElements(By.CssSelector("button.topbar-logout")).FirstOrDefault(b => b.Displayed);
        if (wideLogout is not null)
        {
            session.ClickAndWaitForReload(By.CssSelector("button.topbar-logout"));
        }
        else
        {
            OpenAccountMenu();
            session.ClickAndWaitForReload(By.CssSelector("ul.account-menu form[action*='Logout'] button[type='submit']"));
        }

        session.WaitVisible(By.CssSelector("a[href*='/Account/Login']"));
    }

    public string GetAccountButtonLabel() =>
        session.WaitVisible(By.CssSelector("button.account-btn")).Text.Trim();

    public string? GetAccountButtonEmailTitle() =>
        session.WaitVisible(By.CssSelector("button.account-btn")).GetAttribute("title");

    public string? GetAccountButtonInitials() =>
        session.WaitVisible(By.CssSelector("button.account-btn .avatar")).Text.Trim();

    public IReadOnlyList<string> GetAccountMenuItemTexts()
    {
        OpenAccountMenu();
        return session.Driver.FindElements(By.CssSelector("ul.account-menu .dropdown-item"))
            .Where(e => e.Displayed && !string.IsNullOrWhiteSpace(e.Text))
            .Select(e => e.Text.Trim())
            .ToList();
    }

    public string GetAccountMenuHeaderText()
    {
        OpenAccountMenu();
        return session.WaitVisible(By.CssSelector("ul.account-menu")).Text;
    }

    public bool HasWideTopNavLink(string label) =>
        session.Driver.FindElements(By.CssSelector("header.topbar nav.topnav a.topnav-link"))
            .Any(a => a.Displayed && string.Equals(a.Text.Trim(), label, StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<string> GetWideTopNavLinks() =>
        session.Driver.FindElements(By.CssSelector("header.topbar nav.topnav a.topnav-link"))
            .Where(a => a.Displayed)
            .Select(a => a.Text.Trim())
            .ToList();

    public IReadOnlyList<string> GetFooterLinks() =>
        session.Driver.FindElements(By.CssSelector("footer.site-footer a"))
            .Select(a => a.Text.Trim())
            .ToList();

    public bool HasMessagesLink() =>
        session.Driver.FindElements(By.CssSelector("header.topbar a[href='/Messages']")).Any(a => a.Displayed);

    public string? GetMessagesUnreadBadgeText() =>
        session.Driver.FindElements(By.CssSelector("header.topbar a[href='/Messages'] span.badge.bg-danger"))
            .FirstOrDefault(e => e.Displayed)?.Text.Trim();

    public bool HasSavedLink() =>
        session.Driver.FindElements(By.CssSelector("header.topbar a[href='/SavedPets']")).Any(a => a.Displayed);

    public string? GetSavedCountBadgeText() =>
        session.Driver.FindElements(By.CssSelector("header.topbar a[href='/SavedPets'] span[data-saved-count]"))
            .FirstOrDefault(e => e.Displayed)?.Text.Trim();

    public bool HasWideLogoutButton() =>
        session.Driver.FindElements(By.CssSelector("header.topbar button.topbar-logout")).Any(b => b.Displayed);

    public bool HasSearchBoxDisplayed() =>
        session.Driver.FindElements(By.Id("topbar-search-input")).Any(i => i.Displayed);

    public IReadOnlyList<string> OpenMobileMenuAndGetLinks()
    {
        session.Click(By.CssSelector("button[data-bs-target='#site-menu']"));
        session.WaitVisible(By.CssSelector("#site-menu.offcanvas.show"));
        return session.Driver.FindElements(By.CssSelector("#site-menu a.rail-link"))
            .Where(a => a.Displayed)
            .Select(a => a.Text.Trim())
            .ToList();
    }

    public void CloseMobileMenu()
    {
        var closeBtn = session.Driver.FindElements(By.CssSelector("#site-menu.show button[data-bs-dismiss='offcanvas']")).FirstOrDefault();
        if (closeBtn is not null && closeBtn.Displayed)
        {
            closeBtn.Click();
            session.WaitUntil(d => d.FindElements(By.CssSelector("#site-menu.show")).Count == 0, "Expected mobile drawer to close.");
        }
    }
}
