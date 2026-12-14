using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;

namespace StrayPetsAdoption.E2E.Tests.PageObjects;

public sealed record PendingVerificationRow(string Name, string Email, string Type, string ReviewHref);

public sealed class AdminVerificationsPage(BrowserSession session)
{
    public void Open()
    {
        session.GoTo("/Admin/Verifications");
        session.WaitVisible(By.XPath("//h1[normalize-space()='Verification queue']"));
    }

    public IReadOnlyList<PendingVerificationRow> GetQueueRows()
    {
        var rows = session.Driver.FindElements(By.CssSelector("table tbody tr"));
        var list = new List<PendingVerificationRow>(rows.Count);
        foreach (var row in rows)
        {
            var cells = row.FindElements(By.TagName("td"));
            if (cells.Count < 5)
            {
                continue;
            }

            var reviewLink = cells[4].FindElement(By.TagName("a")).GetAttribute("href") ?? string.Empty;
            list.Add(new PendingVerificationRow(
                cells[0].Text.Trim(),
                cells[1].Text.Trim(),
                cells[2].Text.Trim(),
                reviewLink));
        }

        return list;
    }

    public string OpenReviewForEmail(string email)
    {
        Open();
        var row = GetQueueRows().FirstOrDefault(r => string.Equals(r.Email, email, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"User '{email}' was not found in Admin Verification queue.");

        session.GoTo(row.ReviewHref);
        session.WaitVisible(By.CssSelector("h1"));
        return session.Driver.Url;
    }
}

public sealed class AdminReviewPage(BrowserSession session)
{
    public bool HasIdImagePreviewLoaded()
    {
        var img = session.Driver.FindElements(By.CssSelector("img[alt='Submitted document']")).FirstOrDefault();
        if (img is null)
        {
            return false;
        }

        var loaded = ((IJavaScriptExecutor)session.Driver).ExecuteScript(
            "return arguments[0].complete && arguments[0].naturalWidth > 0;", img);
        return loaded is true;
    }

    public IWebElement? FindOpenPdfLink() =>
        session.Driver.FindElements(By.XPath("//a[normalize-space()='Open PDF']")).FirstOrDefault();

    public IReadOnlyList<string> GetDocumentUrls() =>
        session.Driver.FindElements(By.CssSelector("a[href*='/Admin/Verifications/Document']"))
            .Select(a => a.GetAttribute("href")!)
            .Where(href => !href.Contains("download=", StringComparison.OrdinalIgnoreCase))
            .Distinct()
            .ToList();

    public IReadOnlyList<string> GetDownloadUrls() =>
        session.Driver.FindElements(By.XPath("//a[normalize-space()='Download']"))
            .Select(a => a.GetAttribute("href")!)
            .ToList();

    public string? GetValidIdHeadingText() =>
        session.Driver.FindElements(By.XPath("//h2[starts-with(normalize-space(), 'Valid ID:')]"))
            .FirstOrDefault()?.Text.Trim();

    public string? GetShelterHeadingText() =>
        session.Driver.FindElements(By.XPath("//h2[starts-with(normalize-space(), 'Shelter certificate:')]"))
            .FirstOrDefault()?.Text.Trim();

    public void ApproveDocument(string documentType)
    {
        var approveButton = By.XPath($"//form[.//input[@name='Type' and @value='{documentType}']]//button[normalize-space()='Approve']");
        session.ConfirmAndWaitForReload(approveButton);
    }

    public void RejectDocument(string documentType, string reason, bool bypassHtmlRequired = false)
    {
        var reasonInputBy = By.XPath($"//form[.//input[@name='Type' and @value='{documentType}']]//input[@name='Reason']");
        var rejectBtnBy = By.XPath($"//form[.//input[@name='Type' and @value='{documentType}']]//button[normalize-space()='Reject']");

        var input = session.WaitVisible(reasonInputBy);
        if (bypassHtmlRequired)
        {
            ((IJavaScriptExecutor)session.Driver).ExecuteScript("arguments[0].removeAttribute('required');", input);
        }

        input.Clear();
        if (!string.IsNullOrEmpty(reason))
        {
            input.SendKeys(reason);
        }

        session.ConfirmAndWaitForReload(rejectBtnBy);
    }
}

public sealed record AdminUserRow(string Email, string Name, string Type, string AccountState, string ViewHref);

public sealed record AdminListingRow(string PetName, string OwnerEmail, string Status, string Visibility, string InspectHref);

public sealed record ModerationHistoryEntry(string When, string AdminEmail, string Action, string Reason);

public sealed class AdminUsersPage(BrowserSession session)
{
    public IReadOnlyList<AdminUserRow> Search(string? search, bool suspendedOnly = false)
    {
        var query = $"/Admin/Users?search={Uri.EscapeDataString(search ?? string.Empty)}&suspendedOnly={(suspendedOnly ? "true" : "false")}";
        session.GoTo(query);
        session.WaitVisible(By.XPath("//h1[normalize-space()='Users']"));
        return session.Driver.FindElements(By.CssSelector("table tbody tr"))
            .Select(row =>
            {
                var cells = row.FindElements(By.TagName("td"));
                return new AdminUserRow(
                    cells[0].Text.Trim(),
                    cells[1].Text.Trim(),
                    cells[2].Text.Trim(),
                    cells[5].Text.Trim(),
                    cells[6].FindElement(By.TagName("a")).GetAttribute("href") ?? string.Empty);
            })
            .ToList();
    }

    public string OpenDetailsByEmail(string email)
    {
        var row = Search(email).FirstOrDefault(r => string.Equals(r.Email, email, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"User '{email}' was not found in Admin Users.");
        session.GoTo(row.ViewHref);
        session.WaitVisible(By.CssSelector("h1"));
        return session.Driver.Url;
    }

    public bool HasSuspendForm() =>
        session.Driver.FindElements(By.CssSelector("form[action*='Suspend'], form[action*='Reinstate']")).Count > 0;

    public void TrySuspendWithoutReason(string email)
    {
        OpenDetailsByEmail(email);
        var input = session.WaitVisible(By.Id("Reason"));
        ((IJavaScriptExecutor)session.Driver).ExecuteScript("arguments[0].removeAttribute('required');", input);
        input.Clear();
        session.ConfirmAndWaitForReload(By.XPath("//button[normalize-space()='Suspend account']"));
    }

    public void SuspendByEmail(string email, string reason)
    {
        OpenDetailsByEmail(email);
        session.Type(By.Id("Reason"), reason);
        session.ConfirmAndWaitForReload(By.XPath("//button[normalize-space()='Suspend account']"));
        session.WaitUntil(d => d.PageSource.Contains("Account suspended."), "Expected suspension confirmation.");
    }

    public void ReinstateByEmail(string email, string reason)
    {
        OpenDetailsByEmail(email);
        session.Type(By.Id("Reason"), reason);
        session.ConfirmAndWaitForReload(By.XPath("//button[normalize-space()='Reinstate account']"));
        session.WaitUntil(d => d.PageSource.Contains("Account reinstated."), "Expected reinstatement confirmation.");
    }

    public IReadOnlyList<ModerationHistoryEntry> GetHistory() =>
        AdminHistoryReader.Read(session);
}

public sealed record AdminDashboardCard(string Label, int Count, string? Href);

public sealed class AdminDashboardPage(BrowserSession session)
{
    public void Open()
    {
        session.GoTo("/Admin/Dashboard");
        session.WaitVisible(By.XPath("//h1[normalize-space()='Admin dashboard']"));
    }

    public IReadOnlyList<AdminDashboardCard> GetCards()
    {
        var cols = session.Driver.FindElements(By.CssSelector("main .row .col"));
        var list = new List<AdminDashboardCard>(cols.Count);
        foreach (var col in cols)
        {
            var card = col.FindElement(By.CssSelector(".card"));
            var href = card.TagName.Equals("a", StringComparison.OrdinalIgnoreCase)
                ? card.GetAttribute("href")
                : null;
            var count = int.Parse(card.FindElement(By.CssSelector(".display-6")).Text.Trim());
            var label = card.FindElement(By.CssSelector(".fw-semibold")).Text.Trim();
            list.Add(new AdminDashboardCard(label, count, href));
        }

        return list;
    }

    public int GetCardCount(string label) =>
        GetCards().Single(c => string.Equals(c.Label, label, StringComparison.Ordinal)).Count;

    public void ClickCard(string label)
    {
        session.ClickAndWaitForReload(By.XPath($"//main//a[contains(@class,'card') and .//*[normalize-space()='{label}']]"));
    }

    public IReadOnlyList<(string Label, string Href)> GetActionButtons() =>
        session.Driver.FindElements(By.CssSelector("main > p a.btn"))
            .Select(a => (a.Text.Trim(), a.GetAttribute("href") ?? string.Empty))
            .ToList();
}

public sealed class AdminListingsPage(BrowserSession session)
{
    public IReadOnlyList<AdminListingRow> Search(string? search, bool removedOnly = false)
    {
        var query = $"/Admin/Listings?search={Uri.EscapeDataString(search ?? string.Empty)}&removedOnly={(removedOnly ? "true" : "false")}";
        session.GoTo(query);
        session.WaitVisible(By.XPath("//h1[normalize-space()='Listings']"));
        return session.Driver.FindElements(By.CssSelector("table tbody tr"))
            .Select(row =>
            {
                var cells = row.FindElements(By.TagName("td"));
                return new AdminListingRow(
                    cells[0].Text.Trim(),
                    cells[1].Text.Trim(),
                    cells[2].Text.Trim(),
                    cells[3].Text.Trim(),
                    cells[4].FindElement(By.TagName("a")).GetAttribute("href") ?? string.Empty);
            })
            .ToList();
    }

    public void Inspect(int petId)
    {
        session.GoTo($"/Admin/Listings/Edit/{petId}");
        session.WaitVisible(By.Id("edit-form"));
    }

    public void SaveChanges(
        string? newName = null,
        string? newHealthStatus = null,
        string? newStory = null,
        string? moderationNote = null,
        string? reason = null,
        IReadOnlyList<int>? removePhotoIndices = null,
        bool bypassClientValidation = false)
    {
        if (newName is not null)
        {
            session.Type(By.Id("Name"), newName);
        }

        if (newHealthStatus is not null)
        {
            session.Type(By.Id("HealthStatus"), newHealthStatus);
        }

        if (newStory is not null)
        {
            session.Type(By.Id("Story"), newStory);
        }

        if (moderationNote is not null)
        {
            session.Type(By.Id("ModerationNote"), moderationNote);
        }

        if (reason is not null)
        {
            session.Type(By.Id("Reason"), reason);
        }

        if (removePhotoIndices is not null)
        {
            var boxes = session.Driver.FindElements(By.CssSelector("input[name='RemovePhotoIds']"));
            foreach (var index in removePhotoIndices)
            {
                if (!boxes[index].Selected)
                {
                    session.ScrollIntoView(boxes[index]);
                    boxes[index].Click();
                }
            }
        }

        if (bypassClientValidation)
        {
            ((IJavaScriptExecutor)session.Driver).ExecuteScript(
                "document.getElementById('edit-form').noValidate = true; if (window.jQuery) { jQuery('#edit-form').off('submit.validate'); }");
        }

        session.ClickAndWaitForReload(By.XPath("//form[@id='edit-form']//button[normalize-space()='Save Changes']"));
    }

    public void RemoveListing(int petId, string reason)
    {
        Inspect(petId);
        session.Type(By.Id("ModerationReason"), reason);
        session.ConfirmAndWaitForReload(By.XPath("//button[@form='moderation-form' and normalize-space()='Remove Listing']"));
        session.WaitUntil(d => d.PageSource.Contains("Removed by admin"), "Expected listing to be marked removed.");
    }

    public void RestoreListing(int petId, string reason)
    {
        Inspect(petId);
        session.Type(By.Id("ModerationReason"), reason);
        session.ConfirmAndWaitForReload(By.XPath("//button[@form='moderation-form' and normalize-space()='Restore Listing']"));
        session.WaitUntil(d => d.PageSource.Contains("Listing restored."), "Expected listing to be restored.");
    }

    public string GetModerationNoteValue() =>
        session.WaitExists(By.Id("ModerationNote")).GetAttribute("value") ?? string.Empty;

    public int GetPhotoDeleteCheckboxCount() =>
        session.Driver.FindElements(By.CssSelector("input[name='RemovePhotoIds']")).Count;

    public void ClickViewAdoptionChat() =>
        session.ClickAndWaitForReload(By.XPath("//a[contains(normalize-space(), 'View the adoption chat')]"));

    public IReadOnlyList<ModerationHistoryEntry> GetHistory() =>
        AdminHistoryReader.Read(session);
}

internal static class AdminHistoryReader
{
    public static IReadOnlyList<ModerationHistoryEntry> Read(BrowserSession session)
    {
        var tables = session.Driver.FindElements(By.XPath("//h2[normalize-space()='Moderation history']/following-sibling::table[1]"));
        if (tables.Count == 0)
        {
            return [];
        }

        return tables[0].FindElements(By.CssSelector("tbody tr"))
            .Select(row =>
            {
                var cells = row.FindElements(By.TagName("td"));
                return new ModerationHistoryEntry(
                    cells[0].Text.Trim(),
                    cells[1].Text.Trim(),
                    cells[2].Text.Trim(),
                    cells[3].Text.Trim());
            })
            .ToList();
    }
}

public sealed record AuditLogTableRow(
    string When,
    string AdminEmail,
    string Action,
    string Member,
    string Listing,
    string Reason,
    IWebElement ReasonCell);

public sealed class AdminAuditLogsPage(BrowserSession session)
{
    public void Open()
    {
        session.GoTo("/Admin/AuditLogs");
        session.WaitVisible(By.XPath("//h1[normalize-space()='Audit log']"));
    }

    public int GetTotalEntriesCount()
    {
        var text = session.WaitVisible(By.XPath("//main//p[contains(., 'entry') or contains(., 'entries')]")).Text.Trim();
        return int.Parse(text.Split(' ')[0]);
    }

    public string GetSelectedActionValue() =>
        new OpenQA.Selenium.Support.UI.SelectElement(session.WaitVisible(By.Id("type"))).SelectedOption.GetAttribute("value") ?? string.Empty;

    public void FilterBy(string? action = null, string? search = null)
    {
        if (action is not null)
        {
            session.SelectByValue(By.Id("type"), action);
        }

        if (search is not null)
        {
            session.Type(By.Id("search"), search);
        }

        session.ClickAndWaitForReload(By.XPath("//form[@role='search']//button[normalize-space()='Filter']"));
    }

    public void ClickClear() =>
        session.ClickAndWaitForReload(By.XPath("//form[@role='search']//a[normalize-space()='Clear']"));

    public bool HasEditOrDeleteControls() =>
        session.Driver.FindElements(By.CssSelector("table button, table form, table a[href*='AuditLogs/Delete'], table a[href*='AuditLogs/Edit']")).Count > 0;

    public IReadOnlyList<AuditLogTableRow> GetRows()
    {
        var rows = session.Driver.FindElements(By.CssSelector("table tbody tr"));
        var list = new List<AuditLogTableRow>(rows.Count);
        foreach (var row in rows)
        {
            var cells = row.FindElements(By.TagName("td"));
            list.Add(new AuditLogTableRow(
                cells[0].Text.Trim(),
                cells[1].Text.Trim(),
                cells[2].Text.Trim(),
                cells[3].Text.Trim(),
                cells[4].Text.Trim(),
                cells[5].Text.Trim(),
                cells[5]));
        }

        return list;
    }

    public bool HasNextLink() =>
        session.Driver.FindElements(By.XPath("//nav[@aria-label='Pages']//a[normalize-space()='Next']")).Count > 0;

    public bool HasPreviousLink() =>
        session.Driver.FindElements(By.XPath("//nav[@aria-label='Pages']//a[normalize-space()='Previous']")).Count > 0;

    public void ClickNext() =>
        session.ClickAndWaitForReload(By.XPath("//nav[@aria-label='Pages']//a[normalize-space()='Next']"));

    public void ClickPrevious() =>
        session.ClickAndWaitForReload(By.XPath("//nav[@aria-label='Pages']//a[normalize-space()='Previous']"));

    public string? GetPageIndicatorText() =>
        session.Driver.FindElements(By.XPath("//nav[@aria-label='Pages']//span[starts-with(normalize-space(), 'Page ')]"))
            .FirstOrDefault()?.Text.Trim();
}
