using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using StrayPetsAdoption.E2E.Tests.Infrastructure;

namespace StrayPetsAdoption.E2E.Tests.PageObjects;

/// <summary>The listing form's Species pills and age fields (Views/Shared/_PetFormBasics.cshtml, wwwroot/js/pet-form.js).</summary>
public static class PetAgeFormHelper
{
    /// <summary>Clicks the species pill, then fills a Known age in months with the life stage that fits it.</summary>
    public static void ChooseSpeciesAndAge(BrowserSession session, string species, int ageMonths)
    {
        session.Click(By.CssSelector($"[data-species-pill='{species}']"));
        session.WaitUntil(d => d.FindElement(By.Id("Species")).GetAttribute("value") == species, $"Expected the {species} pill to set Species.");
        session.Click(By.Id("AgeInformation-Known"));
        session.SelectByText(By.Id("AgeGroup"), AgeGroupFor(species, ageMonths));
        session.Type(By.Id("AgeMonths"), ageMonths.ToString());
    }

    /// <summary>The same stages as PetAge.GroupForMonths.</summary>
    public static string AgeGroupFor(string species, int months) => months switch
    {
        < 12 => species switch { "Dog" => "Puppy", "Cat" => "Kitten", _ => "Baby" },
        < 36 => "Young",
        < 96 => "Adult",
        _ => "Senior",
    };
}

public static class AddressCascadeHelper
{
    public static void SelectCascade(
        BrowserSession session,
        string region,
        string province,
        string city,
        string? barangay = null)
    {
        SelectOption(session, "region", region);
        SelectOption(session, "province", province);
        SelectOption(session, "city", city);
        if (!string.IsNullOrEmpty(barangay))
        {
            SelectOption(session, "barangay", barangay);
        }
    }

    public static void SelectOption(BrowserSession session, string level, string expectedValue)
    {
        var by = By.CssSelector($"select[data-address-level='{level}']");
        session.WaitUntil(d =>
        {
            var elements = d.FindElements(by);
            if (elements.Count == 0 || !elements[0].Displayed || !elements[0].Enabled)
            {
                return false;
            }

            var options = elements[0].FindElements(By.TagName("option"));
            return options.Any(o => string.Equals(o.Text.Trim(), expectedValue, StringComparison.OrdinalIgnoreCase)
                || string.Equals(o.GetAttribute("value")?.Trim(), expectedValue, StringComparison.OrdinalIgnoreCase));
        }, $"Timed out waiting for address dropdown '{level}' to contain '{expectedValue}'.");

        var select = new SelectElement(session.Driver.FindElement(by));
        var match = select.Options.First(o =>
            string.Equals(o.Text.Trim(), expectedValue, StringComparison.OrdinalIgnoreCase)
            || string.Equals(o.GetAttribute("value")?.Trim(), expectedValue, StringComparison.OrdinalIgnoreCase));
        select.SelectByValue(match.GetAttribute("value")!);
    }

    public static IReadOnlyList<string> GetOptionValues(BrowserSession session, string level)
    {
        var by = By.CssSelector($"select[data-address-level='{level}']");
        session.WaitUntil(d => d.FindElements(by).Any(e => e.Displayed));
        return new SelectElement(session.Driver.FindElement(by)).Options
            .Select(o => o.GetAttribute("value") ?? string.Empty)
            .ToList();
    }

    public static string GetSelectedValue(BrowserSession session, string level)
    {
        var by = By.CssSelector($"select[data-address-level='{level}'], input[data-address-level='{level}']");
        try
        {
            return session.Driver.FindElements(by).FirstOrDefault()?.GetAttribute("value") ?? string.Empty;
        }
        catch (StaleElementReferenceException)
        {
            return string.Empty;
        }
    }
}

public sealed class PetCreatePage(BrowserSession session)
{
    public void Open() => session.GoTo("/MyPets/Create");

    public int CreatePet(
        string name,
        string species,
        string breed,
        int ageMonths,
        string sex,
        string size,
        string healthStatus,
        string story,
        string photoPath)
    {
        Open();
        session.WaitVisible(By.Id("Name"));

        session.Type(By.Id("Name"), name);
        PetAgeFormHelper.ChooseSpeciesAndAge(session, species, ageMonths);
        session.Type(By.Id("Breed"), breed);
        session.SelectByText(By.Id("Sex"), sex);
        session.SelectByText(By.Id("Size"), size);
        session.Type(By.Id("HealthStatus"), healthStatus);
        session.Type(By.Id("Story"), story);

        AddressCascadeHelper.SelectCascade(
            session,
            region: "Region IV-A (CALABARZON)",
            province: "Cavite",
            city: "City of Dasmariñas");

        session.UploadFile(By.Id("Photos"), photoPath);
        session.Click(By.CssSelector("form.listing-form button[type='submit']"));
        session.WaitUntil(d => d.Url.Contains("/MyPets", StringComparison.OrdinalIgnoreCase)
            && !d.Url.Contains("/MyPets/Create", StringComparison.OrdinalIgnoreCase),
            $"Expected redirect to /MyPets after listing '{name}'.");

        var petLink = session.WaitVisible(By.XPath($"//table[@id='my-pets']//a[normalize-space()='{name}']"));
        var href = petLink.GetAttribute("href") ?? throw new InvalidOperationException($"Missing href for pet '{name}'.");
        return int.Parse(href.Split('/').Last());
    }
}

public sealed class BrowsePetsPage(BrowserSession session)
{
    public void Search(string query)
    {
        session.GoTo($"/Pets?Search={Uri.EscapeDataString(query)}");
        session.WaitVisible(By.Id("browse-title"));
    }

    public IWebElement? FindCardByPetName(string petName) =>
        session.Driver.FindElements(By.CssSelector("article.pet-card"))
            .FirstOrDefault(card => card.FindElements(By.CssSelector(".card-title a"))
                .Any(a => string.Equals(a.Text.Trim(), petName, StringComparison.OrdinalIgnoreCase)));

    public string? GetCardVerifiedBadgeText(string petName)
    {
        var card = FindCardByPetName(petName);
        return card?.FindElements(By.CssSelector(".verified-tag")).FirstOrDefault()?.Text.Trim();
    }

    public string? GetCardOwnerLine(string petName)
    {
        var card = FindCardByPetName(petName);
        return card?.FindElements(By.XPath(".//p[starts-with(normalize-space(), 'By ')]"))
            .FirstOrDefault()?.Text.Trim();
    }
}

public sealed class PetDetailsPage(BrowserSession session)
{
    public void Open(int petId)
    {
        session.GoTo($"/Pets/Details/{petId}");
        session.WaitVisible(By.CssSelector("h1.pet-name"));
    }

    public string GetListedByText() =>
        session.WaitVisible(By.XPath("//dl[contains(@class,'facts')]//dt[normalize-space()='Listed by']/following-sibling::dd[1]")).Text.Trim();

    public string? GetListedByBadgeText() =>
        session.Driver.FindElements(By.XPath("//dl[contains(@class,'facts')]//dt[normalize-space()='Listed by']/following-sibling::dd[1]//span[contains(@class,'verified-tag')]"))
            .FirstOrDefault()?.Text.Trim();

    public void ClickApplyToAdopt()
    {
        session.Click(By.XPath("//a[normalize-space()='Apply to adopt']"));
    }

    public PublicProfilePage ClickListedByProfile()
    {
        session.ClickAndWaitForReload(By.XPath("//dl[contains(@class,'facts')]//dt[normalize-space()='Listed by']/following-sibling::dd[1]/a"));
        session.WaitVisible(By.Id("profile-name"));
        return new PublicProfilePage(session);
    }
}

public sealed class ApplyPage(BrowserSession session)
{
    public void Open(int petId)
    {
        session.GoTo($"/AdoptionApplications/Create?petId={petId}");
        session.WaitVisible(By.Id("Reason"));
    }

    public void SubmitApplication(
        int petId,
        string reason,
        bool? saveToProfile = null,
        string region = "Region IV-A (CALABARZON)",
        string province = "Cavite",
        string city = "City of Dasmariñas",
        string barangay = "Burol I",
        string street = "123 Sample St.",
        string postalCode = "4114",
        string contactNumber = "09171234567",
        string livingSituation = "Fenced house with indoor space",
        string otherPets = "None")
    {
        Open(petId);
        FillAndSubmit(
            reason, saveToProfile, region, province, city, barangay,
            street, postalCode, contactNumber, livingSituation, otherPets);
    }

    public void FillAndSubmit(
        string reason,
        bool? saveToProfile = null,
        string region = "Region IV-A (CALABARZON)",
        string province = "Cavite",
        string city = "City of Dasmariñas",
        string barangay = "Burol I",
        string street = "123 Sample St.",
        string postalCode = "4114",
        string contactNumber = "09171234567",
        string livingSituation = "Fenced house with indoor space",
        string otherPets = "None")
    {
        session.Type(By.Id("Reason"), reason);
        session.Type(By.Id("LivingSituation"), livingSituation);
        session.Type(By.Id("OtherPets"), otherPets);
        session.Type(By.Id("ContactNumber"), contactNumber);

        AddressCascadeHelper.SelectCascade(session, region, province, city, barangay);

        session.Type(By.Id("StreetAddress"), street);
        session.Type(By.Id("PostalCode"), postalCode);
        SetSaveToProfile(saveToProfile);

        session.Click(By.XPath("//button[normalize-space()='Submit application']"));
        session.WaitUntil(d => d.Url.Contains("/AdoptionApplications", StringComparison.OrdinalIgnoreCase)
            && !d.Url.Contains("/Create", StringComparison.OrdinalIgnoreCase),
            "Expected redirect to My Applications after submitting application.");
    }

    public void SetSaveToProfile(bool? saveToProfile)
    {
        if (saveToProfile is not { } desired)
        {
            return;
        }

        var box = session.WaitExists(By.Id("SaveToProfile"));
        if (box.Selected != desired)
        {
            session.Click(By.Id("SaveToProfile"));
        }
    }

    public bool IsSaveToProfileChecked() => session.WaitExists(By.Id("SaveToProfile")).Selected;

    public void SubmitExpectingErrors() =>
        session.Click(By.XPath("//button[normalize-space()='Submit application']"));
}

public sealed class ApplicationReviewsPage(BrowserSession session)
{
    public void Open(int petId)
    {
        session.GoTo($"/ApplicationReviews?petId={petId}");
        session.WaitVisible(By.CssSelector("h1"));
    }

    public string? GetApplicantBadgeText(string applicantFullName)
    {
        var heading = session.Driver.FindElements(By.CssSelector(".card h2"))
            .FirstOrDefault(h => h.Text.Contains(applicantFullName, StringComparison.OrdinalIgnoreCase));
        return heading?.FindElements(By.CssSelector(".verified-tag")).FirstOrDefault()?.Text.Trim();
    }

    public IWebElement FindCardForApplicant(string applicantFullName) =>
        session.Driver.FindElements(By.CssSelector("main .card"))
            .First(c => c.Text.Contains(applicantFullName, StringComparison.OrdinalIgnoreCase));

    public void ApproveForApplicant(string applicantFullName)
    {
        var card = FindCardForApplicant(applicantFullName);
        var btn = card.FindElement(By.XPath(".//button[normalize-space()='Approve']"));
        session.ConfirmElementAndWaitForReload(btn);
    }

    public void RejectForApplicant(string applicantFullName)
    {
        var card = FindCardForApplicant(applicantFullName);
        var btn = card.FindElement(By.XPath(".//button[normalize-space()='Reject']"));
        session.ConfirmElementAndWaitForReload(btn);
    }

    public int CountDecisionButtons() =>
        session.Driver.FindElements(By.XPath("//main//button[normalize-space()='Approve' or normalize-space()='Reject']")).Count;

    public string? GetOpenChatHrefForApplicant(string applicantFullName)
    {
        var card = FindCardForApplicant(applicantFullName);
        return card.FindElements(By.XPath(".//a[normalize-space()='Open chat']"))
            .FirstOrDefault()?.GetAttribute("href");
    }

    public ChatConversationPage ClickOpenChatForApplicant(string applicantFullName)
    {
        var card = FindCardForApplicant(applicantFullName);
        var link = card.FindElement(By.XPath(".//a[normalize-space()='Open chat']"));
        var anchor = session.WaitVisible(By.CssSelector("main"));
        session.ScrollIntoView(link);
        link.Click();
        session.WaitUntil(_ => { try { return !anchor.Displayed && false; } catch (StaleElementReferenceException) { return true; } });
        session.WaitUntil(d => ((IJavaScriptExecutor)d).ExecuteScript("return document.readyState")?.ToString() == "complete");
        session.WaitVisible(By.Id("chat"));
        return new ChatConversationPage(session);
    }

    public PublicProfilePage ClickApplicantProfile(string applicantFullName)
    {
        var card = FindCardForApplicant(applicantFullName);
        var link = card.FindElement(By.CssSelector("h2 a[href*='/Profile/Details']"));
        var anchor = session.WaitVisible(By.CssSelector("main"));
        session.ScrollIntoView(link);
        link.Click();
        session.WaitUntil(_ => { try { return !anchor.Displayed && false; } catch (StaleElementReferenceException) { return true; } });
        session.WaitUntil(d => ((IJavaScriptExecutor)d).ExecuteScript("return document.readyState")?.ToString() == "complete");
        session.WaitVisible(By.Id("profile-name"));
        return new PublicProfilePage(session);
    }
}

public sealed record PublicSocialLink(string Label, string Href, string Target, bool HasIcon);

public sealed class PublicProfilePage(BrowserSession session)
{
    public void Open(string userId)
    {
        session.GoTo($"/Profile/Details/{userId}");
        session.WaitVisible(By.Id("profile-name"));
    }

    public ProfileEditPage ClickEditProfile()
    {
        session.ClickAndWaitForReload(By.XPath("//section[contains(@class,'profile-card')]//a[normalize-space()='Edit profile']"));
        session.WaitVisible(By.Id("Bio"));
        return new ProfileEditPage(session);
    }

    public ProfileEditPage ClickAddProfileDetails()
    {
        session.ClickAndWaitForReload(By.XPath("//a[normalize-space()='Add profile details']"));
        session.WaitVisible(By.Id("Bio"));
        return new ProfileEditPage(session);
    }

    public string GetProfileName() => session.WaitVisible(By.Id("profile-name")).Text.Trim();

    public string? GetVerifiedBadgeText() =>
        session.Driver.FindElements(By.CssSelector(".profile-meta .verified-tag")).FirstOrDefault()?.Text.Trim();

    public string GetMetaText() => session.WaitVisible(By.CssSelector(".profile-meta")).Text.Trim();

    public string? GetPlaceText() =>
        session.Driver.FindElements(By.CssSelector(".profile-place")).FirstOrDefault()?.Text.Trim();

    public bool HasAvatarImage() =>
        session.Driver.FindElements(By.CssSelector("img.profile-avatar")).Any(e => e.Displayed);

    public bool HasInitialsAvatar() =>
        session.Driver.FindElements(By.CssSelector("span.profile-avatar-initials")).Any(e => e.Displayed);

    public string? GetAvatarSrc() =>
        session.Driver.FindElements(By.CssSelector("img.profile-avatar")).FirstOrDefault()?.GetAttribute("src");

    public IReadOnlyList<PublicSocialLink> GetSocialLinks() =>
        session.Driver.FindElements(By.CssSelector("ul.social-links a.social-link"))
            .Select(a => new PublicSocialLink(
                a.FindElement(By.CssSelector("span:not(.visually-hidden)")).Text.Trim(),
                a.GetAttribute("href") ?? string.Empty,
                a.GetAttribute("target") ?? string.Empty,
                a.FindElements(By.TagName("svg")).Count > 0))
            .ToList();

    public IWebElement GetSocialLinkElement(string label) =>
        session.WaitVisible(By.XPath($"//ul[contains(@class,'social-links')]//a[.//span[normalize-space()='{label}']]"));

    public string GetMainText() => session.WaitVisible(By.CssSelector("main")).Text;

    public bool HasEditProfileButton() =>
        session.Driver.FindElements(By.XPath("//div[contains(@class,'profile-actions')]//a[normalize-space()='Edit profile']")).Count > 0;

    public bool HasAccountAndVerificationButton() =>
        session.Driver.FindElements(By.XPath("//div[contains(@class,'profile-actions')]//a[normalize-space()='Account and verification']")).Count > 0;

    public bool HasPetsLookingForHomeSection() =>
        session.Driver.FindElements(By.XPath("//h2[@id='open-pets' and normalize-space()='Pets looking for a home']")).Count > 0;

    public int GetPetCardCount() =>
        session.Driver.FindElements(By.CssSelector(".profile-pets article.pet-card")).Count;
}

public sealed record ChatInboxRow(string Href, string Text, string? PhotoSrc, string? UnreadBadgeText);

public sealed class ChatInboxPage(BrowserSession session)
{
    public void Open()
    {
        session.GoTo("/Messages");
        session.WaitVisible(By.XPath("//h1[normalize-space()='Messages']"));
    }

    public IReadOnlyList<ChatInboxRow> GetItems() =>
        session.Driver.FindElements(By.CssSelector(".list-group a.list-group-item"))
            .Select(a => new ChatInboxRow(
                a.GetAttribute("href") ?? string.Empty,
                a.Text,
                a.FindElements(By.TagName("img")).FirstOrDefault()?.GetAttribute("src"),
                a.FindElements(By.CssSelector("span.badge.bg-danger")).FirstOrDefault()?.Text.Trim()))
            .ToList();

    public void SelectUnreadFilter()
    {
        session.ClickAndWaitForReload(By.CssSelector("label[for='show-unread']"));
    }

    public void SelectAllFilter()
    {
        session.ClickAndWaitForReload(By.CssSelector("label[for='show-all']"));
    }

    public void Search(string query)
    {
        session.Type(By.Id("search"), query);
        session.ClickAndWaitForReload(By.XPath("//form[@role='search']//button[normalize-space()='Search']"));
    }
}

public sealed class ChatConversationPage(BrowserSession session)
{
    public void Open(int conversationId)
    {
        session.GoTo($"/Messages/{conversationId}");
        session.WaitVisible(By.Id("chat"));
    }

    public int GetConversationId() =>
        int.Parse(session.WaitExists(By.Id("chat")).GetAttribute("data-conversation-id")!);

    public string GetHeaderTitle() => session.WaitVisible(By.CssSelector("#chat .sticky-top h1")).Text.Trim();

    public string? GetHeaderPetPhotoSrc() =>
        session.Driver.FindElements(By.CssSelector("#chat .sticky-top img")).FirstOrDefault()?.GetAttribute("src");

    public bool HeaderPetPhotoLoaded()
    {
        var img = session.Driver.FindElements(By.CssSelector("#chat .sticky-top img")).FirstOrDefault();
        if (img is null)
        {
            return false;
        }

        return ((IJavaScriptExecutor)session.Driver).ExecuteScript("return arguments[0].complete && arguments[0].naturalWidth > 0;", img) is true;
    }

    public PublicProfilePage ClickCounterpartProfile()
    {
        session.ClickAndWaitForReload(By.CssSelector("#chat .sticky-top a[href*='/Profile/Details']"));
        session.WaitVisible(By.Id("profile-name"));
        return new PublicProfilePage(session);
    }

    public bool IsHandoverTipVisible() =>
        session.Driver.FindElements(By.Id("handover-tip")).Any(e => e.Displayed);

    public void DismissHandoverTip()
    {
        session.Click(By.CssSelector("#handover-tip button.btn-close"));
        session.WaitUntil(d => d.FindElements(By.Id("handover-tip")).Count == 0, "Expected handover tip to close.");
    }

    public IReadOnlyList<string> GetQuickReplyTexts() =>
        session.Driver.FindElements(By.CssSelector("#quick-replies button[data-quick-reply]"))
            .Select(b => b.GetAttribute("data-quick-reply")!)
            .ToList();

    public void ClickQuickReply(int index) =>
        session.Driver.FindElements(By.CssSelector("#quick-replies button[data-quick-reply]"))[index].Click();

    public string GetBodyValue() => session.WaitExists(By.Id("body")).GetAttribute("value") ?? string.Empty;

    public string GetCharacterCountText() => session.WaitVisible(By.Id("count")).Text.Trim();

    public void SendTextWithButton(string text)
    {
        session.Type(By.Id("body"), text);
        session.Click(By.CssSelector("#send-form button[type='submit']"));
        WaitForMessageTextAndFormReset(text);
    }

    public void SendTextWithEnter(string text)
    {
        var input = session.WaitVisible(By.Id("body"));
        session.ScrollIntoView(input);
        input.Clear();
        input.SendKeys(text);
        input.SendKeys(Keys.Enter);
        WaitForMessageTextAndFormReset(text);
    }

    public void TypeMultilineWithShiftEnterAndSend(string line1, string line2)
    {
        var input = session.WaitVisible(By.Id("body"));
        session.ScrollIntoView(input);
        input.Clear();
        input.SendKeys(line1);
        new OpenQA.Selenium.Interactions.Actions(session.Driver)
            .KeyDown(Keys.Shift)
            .SendKeys(Keys.Enter)
            .KeyUp(Keys.Shift)
            .Perform();
        input.SendKeys(line2);
        Assert.Contains("\n", GetBodyValue());
        session.Click(By.CssSelector("#send-form button[type='submit']"));
        WaitForMessageTextAndFormReset(line1);
    }

    public void SendWithoutJs(string text)
    {
        session.Type(By.Id("body"), text);
        session.ClickAndWaitForReload(By.CssSelector("#send-form button[type='submit']"));
        session.WaitVisible(By.Id("messages"));
    }

    public void ChoosePhoto(string path)
    {
        var input = session.WaitExists(By.Id("photo"));
        input.SendKeys(Path.GetFullPath(path));
    }

    public bool IsPhotoPreviewVisible() =>
        session.Driver.FindElements(By.Id("photo-preview")).Any(e => e.Displayed);

    public void ClearPhotoPreview()
    {
        session.Click(By.Id("photo-clear"));
        session.WaitUntil(d => !d.FindElements(By.Id("photo-preview")).Any(e => e.Displayed), "Expected photo preview to hide.");
    }

    public void SendSelectedPhoto()
    {
        session.Click(By.CssSelector("#send-form button[type='submit']"));
    }

    public string GetSendError() => session.WaitExists(By.Id("send-error")).Text.Trim();

    public string WaitForSendError(string? contains = null)
    {
        session.WaitUntil(d =>
        {
            var err = d.FindElements(By.Id("send-error")).FirstOrDefault()?.Text.Trim() ?? string.Empty;
            return !string.IsNullOrWhiteSpace(err) && (contains is null || err.Contains(contains, StringComparison.Ordinal));
        }, $"Expected chat send error{(contains is null ? "" : $" containing '{contains}'")}.");
        return GetSendError();
    }

    public string GetMessagesText() => session.WaitVisible(By.Id("messages")).Text;

    public int GetMessageCount() => session.Driver.FindElements(By.CssSelector("#messages [data-message-id]")).Count;

    public void WaitForMessageText(string expectedFragment, TimeSpan? timeout = null)
    {
        var wait = timeout.HasValue
            ? new OpenQA.Selenium.Support.UI.WebDriverWait(session.Driver, timeout.Value)
            : session.Wait;
        wait.Until(d => d.FindElements(By.Id("messages")).Any(m => m.Text.Contains(expectedFragment, StringComparison.Ordinal)));
    }

    private void WaitForMessageTextAndFormReset(string expectedFragment)
    {
        session.WaitUntil(d =>
        {
            var err = d.FindElements(By.Id("send-error")).FirstOrDefault()?.Text.Trim() ?? string.Empty;
            if (!string.IsNullOrEmpty(err))
            {
                throw new InvalidOperationException($"Chat send failed while waiting for '{expectedFragment}': {err}");
            }

            var hasMsg = d.FindElements(By.Id("messages")).Any(m => m.Text.Contains(expectedFragment, StringComparison.Ordinal));
            var bodyEmpty = string.IsNullOrEmpty(d.FindElements(By.Id("body")).FirstOrDefault()?.GetAttribute("value"));
            var countReset = d.FindElements(By.Id("count")).FirstOrDefault()?.Text.Trim() == "0";
            return hasMsg && bodyEmpty && countReset;
        }, $"Timed out waiting for chat message '{expectedFragment}' and form reset.");
    }

    public bool IsSeenVisible() =>
        session.Driver.FindElements(By.Id("seen")).Any(e => e.Displayed && e.Text.Contains("Seen", StringComparison.OrdinalIgnoreCase));

    public void WaitForSeenVisible(TimeSpan? timeout = null)
    {
        var wait = timeout.HasValue
            ? new OpenQA.Selenium.Support.UI.WebDriverWait(session.Driver, timeout.Value)
            : session.Wait;
        wait.Until(_ => IsSeenVisible());
    }

    public IReadOnlyList<string> GetChatPhotoUrls() =>
        session.Driver.FindElements(By.CssSelector("#messages img[alt='Photo in chat']"))
            .Select(img => img.GetAttribute("src")!)
            .ToList();

    public bool AllChatPhotosLoaded() =>
        session.Driver.FindElements(By.CssSelector("#messages img[alt='Photo in chat']"))
            .All(img => ((IJavaScriptExecutor)session.Driver).ExecuteScript("return arguments[0].complete && arguments[0].naturalWidth > 0;", img) is true);
}

public sealed record SavedPetCardInfo(
    int PetId,
    string Name,
    string CardText,
    string NoteText,
    string? PhotoSrc,
    bool HasSameCityBadge,
    bool HasApplyButton,
    string ActiveTag);

public sealed class SavedPetsPage(BrowserSession session)
{
    public void Open(string? queryString = null)
    {
        session.GoTo(string.IsNullOrEmpty(queryString) ? "/SavedPets" : $"/SavedPets{queryString}");
        session.WaitVisible(By.XPath("//h1[contains(., 'Saved pets')]"));
    }

    public string GetHeaderCountLabel() =>
        session.WaitVisible(By.XPath("//main//span[contains(., 'of 50 saved')]")).Text.Trim();

    public bool HasAddCityNotice() =>
        session.Driver.FindElements(By.XPath("//main//p[contains(., 'Add your city to')]")).Any(e => e.Displayed);

    public IReadOnlyList<SavedPetCardInfo> GetCards()
    {
        var cards = session.Driver.FindElements(By.CssSelector("#saved-list [data-saved-card]"));
        var list = new List<SavedPetCardInfo>(cards.Count);
        foreach (var card in cards)
        {
            var petId = int.Parse(card.GetAttribute("data-pet-id")!);
            var name = card.FindElement(By.CssSelector("h2 a")).Text.Trim();
            var note = card.FindElement(By.CssSelector("textarea[name='note']")).GetAttribute("value") ?? string.Empty;
            var photoSrc = card.FindElements(By.TagName("img")).FirstOrDefault()?.GetAttribute("src");
            var sameCity = card.FindElements(By.XPath(".//span[contains(@class,'badge') and normalize-space()='Same City as You']")).Count > 0;
            var canApply = card.FindElements(By.XPath(".//a[normalize-space()='Apply to Adopt']")).Count > 0;
            var activeTag = card.FindElements(By.CssSelector("[data-tag-group] button[aria-pressed='true']")).FirstOrDefault()?.Text.Trim() ?? "None";
            list.Add(new SavedPetCardInfo(petId, name, card.Text, note, photoSrc, sameCity, canApply, activeTag));
        }

        return list;
    }

    public SavedPetCardInfo GetCard(int petId) => GetCards().Single(c => c.PetId == petId);

    public void ClickTag(int petId, string tagLabel)
    {
        var btn = session.WaitVisible(By.XPath($"//div[@data-saved-card and @data-pet-id='{petId}']//div[@data-tag-group]//button[normalize-space()='{tagLabel}']"));
        var wasPressed = btn.GetAttribute("aria-pressed") == "true";
        session.ScrollIntoView(btn);
        btn.Click();
        session.WaitUntil(_ =>
            session.Driver.FindElement(By.XPath($"//div[@data-saved-card and @data-pet-id='{petId}']//div[@data-tag-group]//button[normalize-space()='{tagLabel}']"))
                .GetAttribute("aria-pressed") == (wasPressed ? "false" : "true"),
            $"Expected tag '{tagLabel}' on pet {petId} to toggle.");
    }

    public void SaveNote(int petId, string noteText)
    {
        var card = session.WaitVisible(By.CssSelector($"[data-saved-card][data-pet-id='{petId}']"));
        var textarea = card.FindElement(By.CssSelector("textarea[name='note']"));
        session.ScrollIntoView(textarea);
        textarea.Clear();
        textarea.SendKeys(noteText);
        card.FindElement(By.XPath(".//button[normalize-space()='Save note']")).Click();
        session.WaitUntil(_ =>
            card.FindElement(By.CssSelector("[data-note-status]")).Text.Contains("Note saved.", StringComparison.Ordinal),
            $"Expected 'Note saved.' for pet {petId}.");
    }

    public void SetSelected(int petId, bool selected)
    {
        var box = session.WaitExists(By.Id($"select-{petId}"));
        session.ScrollIntoView(box);
        if (box.Selected != selected)
        {
            box.Click();
        }
    }

    public void ClearAllSelections()
    {
        foreach (var box in session.Driver.FindElements(By.CssSelector("input[name='petIds'][form='bulk-form']:checked")))
        {
            session.ScrollIntoView(box);
            box.Click();
        }
    }

    public void RemoveSingleCard(int petId)
    {
        var btn = session.WaitVisible(By.XPath($"//div[@data-saved-card and @data-pet-id='{petId}']//button[normalize-space()='Remove']"));
        session.ScrollIntoView(btn);
        btn.Click();
        session.WaitUntil(d => d.FindElements(By.CssSelector($"[data-saved-card][data-pet-id='{petId}']")).Count == 0,
            $"Expected card for pet {petId} to disappear on Remove.");
    }

    public void ClickUndoRemoveAndWaitReload()
    {
        var btn = session.WaitVisible(By.XPath("//div[contains(@class,'toast-area')]//button[normalize-space()='Undo Remove']"));
        var anchor = session.WaitVisible(By.CssSelector("main"));
        btn.Click();
        session.WaitUntil(_ => { try { return !anchor.Displayed && false; } catch (StaleElementReferenceException) { return true; } });
        session.WaitVisible(By.XPath("//h1[contains(., 'Saved pets')]"));
    }

    public string WaitToastMessage(string? expectedFragment = null)
    {
        session.WaitUntil(d =>
        {
            var toastText = string.Join(" | ", d.FindElements(By.CssSelector(".toast-area .toast")).Select(t => t.Text.Trim()));
            return !string.IsNullOrWhiteSpace(toastText) && (expectedFragment is null || toastText.Contains(expectedFragment, StringComparison.Ordinal));
        }, $"Expected toast{(expectedFragment is null ? "" : $" containing '{expectedFragment}'")}.");
        return string.Join(" | ", session.Driver.FindElements(By.CssSelector(".toast-area .toast")).Select(t => t.Text.Trim()));
    }

    public void WaitToastDismissed() =>
        session.WaitUntil(d => d.FindElements(By.CssSelector(".toast-area .toast")).Count == 0, "Expected undo toast to auto-dismiss.");

    public void Search(string query)
    {
        session.Type(By.Id("search"), query);
        session.ClickAndWaitForReload(By.XPath("//form[@id='saved-filters']//button[normalize-space()='Search']"));
    }

    public void ClickTagFilter(string label) =>
        session.ClickAndWaitForReload(By.XPath($"//nav[@aria-label='Filter by tag']//a[normalize-space()='{label}']"));

    public void SetAvailableOnly(bool availableOnly)
    {
        var toggle = session.WaitVisible(By.Id("availableOnly"));
        if (toggle.Selected != availableOnly)
        {
            var anchor = session.WaitVisible(By.CssSelector("main"));
            session.ScrollIntoView(toggle);
            toggle.Click();
            session.WaitUntil(_ => { try { return !anchor.Displayed && false; } catch (StaleElementReferenceException) { return true; } });
            session.WaitVisible(By.CssSelector("main"));
        }
    }

    public void SelectSort(string optionText)
    {
        var current = new OpenQA.Selenium.Support.UI.SelectElement(session.WaitVisible(By.Id("sort"))).SelectedOption.Text.Trim();
        if (string.Equals(current, optionText, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var anchor = session.WaitVisible(By.CssSelector("main"));
        session.SelectByText(By.Id("sort"), optionText);
        session.WaitUntil(_ => { try { return !anchor.Displayed && false; } catch (StaleElementReferenceException) { return true; } });
        session.WaitVisible(By.CssSelector("main"));
    }

    public CompareSavedPetsPage ClickCompareExpectingPage()
    {
        session.ClickAndWaitForReload(By.CssSelector("button[data-compare]"));
        session.WaitVisible(By.XPath("//h1[normalize-space()='Compare saved pets']"));
        return new CompareSavedPetsPage(session);
    }

    public string ClickCompareExpectingToast()
    {
        session.Click(By.CssSelector("button[data-compare]"));
        return WaitToastMessage("Choose 2 or 3 pets to compare.");
    }

    public void ClickRemoveSelected()
    {
        session.ClickAndWaitForReloadIfNoPrevent(By.CssSelector("button[data-bulk-remove]"));
    }

    public void ClickRemoveSelectedExpectingToast()
    {
        session.Click(By.CssSelector("button[data-bulk-remove]"));
        WaitToastMessage("Undo Remove");
    }

    public void ClickClearAdoptedExpectingToast()
    {
        session.Click(By.XPath("//button[normalize-space()='Clear Adopted Pets']"));
        WaitToastMessage("Undo Remove");
    }

    public void ClickCopyPetLink(int petId)
    {
        session.Click(By.CssSelector($"[data-saved-card][data-pet-id='{petId}'] button[data-copy-pet-link]"));
        WaitToastMessage("Pet link copied.");
    }

    public void ClickCopySummaryText()
    {
        session.Click(By.CssSelector("button[data-copy-summary]"));
        WaitToastMessage("Summary copied.");
    }
}

internal static class BrowserSessionSavedExt
{
    public static void ClickAndWaitForReloadIfNoPrevent(this BrowserSession session, By by) =>
        session.Click(by);
}

public sealed class CompareSavedPetsPage(BrowserSession session)
{
    public string GetTableText() => session.WaitVisible(By.CssSelector("table.compare-table")).Text;

    public IReadOnlyList<string> GetColumnPetNames() =>
        session.Driver.FindElements(By.CssSelector("table.compare-table thead th a"))
            .Select(a => a.Text.Trim())
            .ToList();

    public string GetRowValue(string rowLabel, int zeroBasedPetIndex)
    {
        var cells = session.Driver.FindElements(By.XPath($"//table[contains(@class,'compare-table')]//tbody/tr[./th[normalize-space()='{rowLabel}']]/td"));
        return cells[zeroBasedPetIndex].Text.Trim();
    }
}
