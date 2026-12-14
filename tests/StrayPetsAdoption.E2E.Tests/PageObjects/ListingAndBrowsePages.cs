using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using StrayPetsAdoption.E2E.Tests.Infrastructure;

namespace StrayPetsAdoption.E2E.Tests.PageObjects;

public sealed class PetFormPage(BrowserSession session)
{
    public void OpenCreate()
    {
        session.GoTo("/MyPets/Create");
        session.WaitVisible(By.Id("Name"));
    }

    public void OpenEdit(int petId)
    {
        session.GoTo($"/MyPets/Edit/{petId}");
        session.WaitVisible(By.Id("Name"));
    }

    public void FillBasics(
        string name,
        string species,
        string? breed,
        int ageMonths,
        string sex,
        string size,
        string healthStatus,
        string story)
    {
        session.Type(By.Id("Name"), name);
        session.SelectByText(By.Id("Species"), species);
        if (breed is not null)
        {
            session.Type(By.Id("Breed"), breed);
        }

        session.Type(By.Id("AgeMonths"), ageMonths.ToString());
        session.SelectByText(By.Id("Sex"), sex);
        session.SelectByText(By.Id("Size"), size);
        session.Type(By.Id("HealthStatus"), healthStatus);
        session.Type(By.Id("Story"), story);
    }

    public void SelectLocation(string region, string province, string city) =>
        AddressCascadeHelper.SelectCascade(session, region, province, city);

    public void TypeRawLocation(string region, string province, string city)
    {
        session.Type(By.Id("Region"), region);
        session.Type(By.Id("Province"), province);
        session.Type(By.Id("CityOrMunicipality"), city);
    }

    public void ChoosePhotos(params string[] paths)
    {
        var input = session.WaitExists(By.Id("Photos"));
        session.ScrollIntoView(input);
        input.SendKeys(string.Join("\n", paths.Select(Path.GetFullPath)));
    }

    public string GetPhotoPickerStatus() =>
        session.WaitExists(By.CssSelector("[data-photo-status]")).Text.Trim();

    public IReadOnlyList<IWebElement> GetPreviewTiles() =>
        session.Driver.FindElements(By.CssSelector("ul[data-photo-preview] li.photo-tile"));

    public void ClickMakeCoverOnPreview(int index)
    {
        var tile = GetPreviewTiles()[index];
        var btn = tile.FindElement(By.XPath(".//button[normalize-space()='Make cover']"));
        session.ScrollIntoView(btn);
        btn.Click();
    }

    public void ClickRemoveOnPreview(int index)
    {
        var tile = GetPreviewTiles()[index];
        var btn = tile.FindElement(By.XPath(".//button[normalize-space()='Remove']"));
        session.ScrollIntoView(btn);
        btn.Click();
    }

    public long GetNativeFileCount() =>
        Convert.ToInt64(((IJavaScriptExecutor)session.Driver).ExecuteScript("return document.getElementById('Photos').files.length;"));

    public void ToggleTrait(string traitEnumName)
    {
        session.Click(By.CssSelector($"label[for='trait-{traitEnumName}']"));
    }

    public bool IsTraitChecked(string traitEnumName) =>
        session.WaitExists(By.Id($"trait-{traitEnumName}")).Selected;

    public void SetHealthDetails(
        bool spayedNeutered = false,
        string? vaccinationText = null,
        string? fivFelvText = null,
        string? medicalNotes = null,
        bool fosterNeeded = false)
    {
        var spayed = session.WaitExists(By.Id("IsSpayedNeutered"));
        if (spayed.Selected != spayedNeutered)
        {
            session.Click(By.Id("IsSpayedNeutered"));
        }

        if (vaccinationText is not null)
        {
            session.SelectByText(By.Id("VaccinationStatus"), vaccinationText);
        }

        if (fivFelvText is not null)
        {
            session.SelectByText(By.Id("FivFelvStatus"), fivFelvText);
        }

        if (medicalNotes is not null)
        {
            session.Type(By.Id("MedicalNotes"), medicalNotes);
        }

        var foster = session.WaitExists(By.Id("FosterNeeded"));
        if (foster.Selected != fosterNeeded)
        {
            session.Click(By.Id("FosterNeeded"));
        }
    }

    public IReadOnlyList<string> GetExistingPhotoUrls() =>
        session.Driver.FindElements(By.CssSelector("ul[aria-label='Photos of the listing'] li.photo-tile img"))
            .Select(img => img.GetAttribute("src")!)
            .ToList();

    public void MakeMainExistingPhoto(int index)
    {
        var tiles = session.Driver.FindElements(By.CssSelector("ul[aria-label='Photos of the listing'] li.photo-tile"));
        var btn = tiles[index].FindElement(By.XPath(".//button[normalize-space()='Make main']"));
        session.ScrollIntoView(btn);
        var anchor = session.WaitVisible(By.CssSelector("main"));
        btn.Click();
        session.WaitUntil(_ => { try { return !anchor.Displayed && false; } catch (StaleElementReferenceException) { return true; } });
        session.WaitVisible(By.CssSelector("main"));
    }

    public void DeleteExistingPhoto(int index)
    {
        var tiles = session.Driver.FindElements(By.CssSelector("ul[aria-label='Photos of the listing'] li.photo-tile"));
        var btn = tiles[index].FindElement(By.XPath(".//button[normalize-space()='Delete']"));
        session.ScrollIntoView(btn);
        var anchor = session.WaitVisible(By.CssSelector("main"));
        btn.Click();
        session.WaitUntil(_ => { try { return !anchor.Displayed && false; } catch (StaleElementReferenceException) { return true; } });
        session.WaitVisible(By.CssSelector("main"));
    }

    public int CountExistingDeleteButtons() =>
        session.Driver.FindElements(By.CssSelector("ul[aria-label='Photos of the listing'] button[aria-label='Delete this photo']")).Count;

    public string GetAddPhotoLabelText() =>
        session.WaitExists(By.CssSelector("label[for='Photos']")).Text.Trim();

    public void Save() => session.ClickAndWaitForReload(By.CssSelector(".listing-actions button[type='submit']"));

    public void SubmitWithoutExpectingRedirect() => session.Click(By.CssSelector(".listing-actions button[type='submit']"));
}

public sealed class PetPhotosPage(BrowserSession session)
{
    public void Open(int petId)
    {
        session.GoTo($"/MyPets/Photos/{petId}");
        session.WaitVisible(By.CssSelector("h1"));
    }

    public int GetPhotoCardCount() =>
        session.Driver.FindElements(By.CssSelector("main .row .card")).Count;

    public int GetDeleteButtonCount() =>
        session.Driver.FindElements(By.XPath("//main//button[normalize-space()='Delete']")).Count;

    public void AddPhoto(string filePath, string? caption = null)
    {
        session.UploadFile(By.Id("photo"), filePath);
        if (!string.IsNullOrEmpty(caption))
        {
            session.Type(By.Id("caption"), caption);
        }

        session.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Add photo']"));
    }

    public void SetCaption(int cardIndex, string caption)
    {
        var cards = session.Driver.FindElements(By.CssSelector("main .row .card"));
        var input = cards[cardIndex].FindElement(By.CssSelector("input[name='caption']"));
        session.ScrollIntoView(input);
        input.Clear();
        input.SendKeys(caption);
        var btn = cards[cardIndex].FindElement(By.XPath(".//button[normalize-space()='Save caption']"));
        var anchor = session.WaitVisible(By.CssSelector("main"));
        btn.Click();
        session.WaitUntil(_ => { try { return !anchor.Displayed && false; } catch (StaleElementReferenceException) { return true; } });
        session.WaitVisible(By.CssSelector("main"));
    }

    public void DeletePhoto(int cardIndex)
    {
        var cards = session.Driver.FindElements(By.CssSelector("main .row .card"));
        var btn = cards[cardIndex].FindElement(By.XPath(".//button[normalize-space()='Delete']"));
        session.ScrollIntoView(btn);
        var anchor = session.WaitVisible(By.CssSelector("main"));
        btn.Click();
        session.WaitUntil(_ => { try { return !anchor.Displayed && false; } catch (StaleElementReferenceException) { return true; } });
        session.WaitVisible(By.CssSelector("main"));
    }
}

public sealed class PetDeletePage(BrowserSession session)
{
    public void OpenAndConfirm(int petId)
    {
        session.GoTo($"/MyPets/Delete/{petId}");
        session.WaitVisible(By.XPath("//button[normalize-space()='Delete']"));
        session.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Delete']"));
    }
}

public sealed class MyPetsPage(BrowserSession session)
{
    public void Open()
    {
        session.GoTo("/MyPets");
        session.WaitVisible(By.XPath("//h1[normalize-space()='My pets']"));
    }

    public int GetPetIdByName(string petName)
    {
        var link = session.WaitVisible(By.XPath($"//table[@id='my-pets']//a[normalize-space()='{petName}']"));
        return int.Parse(link.GetAttribute("href")!.Split('/').Last());
    }

    public bool HasPet(string petName) =>
        session.Driver.FindElements(By.XPath($"//table[@id='my-pets']//a[normalize-space()='{petName}']")).Count > 0;

    public string GetRowText(string petName) =>
        session.WaitVisible(By.XPath($"//table[@id='my-pets']//tr[.//a[normalize-space()='{petName}']]")).Text;
}

public sealed class ProfileEditPage(BrowserSession session)
{
    public void Open()
    {
        session.GoTo("/Profile/Edit");
        session.WaitVisible(By.Id("Bio"));
    }

    public void SaveLocation(string region, string province, string city, string? barangay = null)
    {
        Open();
        AddressCascadeHelper.SelectCascade(session, region, province, city, barangay);
        session.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Save profile']"));
    }

    public void SaveFullAddress(string region, string province, string city, string barangay, string street, string postalCode, string? contactNumber = null)
    {
        Open();
        AddressCascadeHelper.SelectCascade(session, region, province, city, barangay);
        session.Type(By.Id("StreetAddress"), street);
        session.Type(By.Id("PostalCode"), postalCode);
        if (contactNumber is not null)
        {
            session.Type(By.Id("ContactNumber"), contactNumber);
        }

        session.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Save profile']"));
    }

    public void WaitForAddressPrefill(string expectedCity, string expectedBarangay)
    {
        session.WaitUntil(_ =>
            string.Equals(AddressCascadeHelper.GetSelectedValue(session, "city"), expectedCity, StringComparison.OrdinalIgnoreCase)
            && string.Equals(AddressCascadeHelper.GetSelectedValue(session, "barangay"), expectedBarangay, StringComparison.OrdinalIgnoreCase),
            $"Expected address prefill city='{expectedCity}', barangay='{expectedBarangay}'.");
    }

    public string GetStreetAddress() => session.WaitExists(By.Id("StreetAddress")).GetAttribute("value") ?? string.Empty;
    public string GetPostalCode() => session.WaitExists(By.Id("PostalCode")).GetAttribute("value") ?? string.Empty;
    public string GetContactNumber() => session.WaitExists(By.Id("ContactNumber")).GetAttribute("value") ?? string.Empty;

    public bool HasServiceAreaField() =>
        session.Driver.FindElements(By.Id("ServiceArea")).Count > 0;

    public string? GetCurrentAvatarSrc() =>
        session.Driver.FindElements(By.CssSelector("img[alt='Your profile photo']")).FirstOrDefault()?.GetAttribute("src");

    public bool HasAllSocialLabelIcons() =>
        session.Driver.FindElements(By.CssSelector("label.social-facebook svg")).Count > 0
        && session.Driver.FindElements(By.CssSelector("label.social-instagram svg")).Count > 0
        && session.Driver.FindElements(By.CssSelector("label.social-tiktok svg")).Count > 0
        && session.Driver.FindElements(By.CssSelector("label.social-globe svg")).Count > 0;

    public void UploadAvatar(string filePath) =>
        session.UploadFile(By.Id("Avatar"), filePath);

    public void SetRemoveAvatar(bool remove)
    {
        var box = session.WaitVisible(By.Id("RemoveAvatar"));
        if (box.Selected != remove)
        {
            session.Click(By.Id("RemoveAvatar"));
        }
    }

    public void SetBioAndServiceArea(string bio, string? serviceArea)
    {
        session.Type(By.Id("Bio"), bio);
        if (serviceArea is not null)
        {
            session.Type(By.Id("ServiceArea"), serviceArea);
        }
    }

    public void SetLinks(string? facebook = null, string? instagram = null, string? tiktok = null, string? website = null)
    {
        if (facebook is not null)
        {
            session.Type(By.Id("FacebookUrl"), facebook);
        }

        if (instagram is not null)
        {
            session.Type(By.Id("InstagramUrl"), instagram);
        }

        if (tiktok is not null)
        {
            session.Type(By.Id("TikTokUrl"), tiktok);
        }

        if (website is not null)
        {
            session.Type(By.Id("WebsiteUrl"), website);
        }
    }

    public void TypeRawAddress(string region, string province, string city, string barangay = "", string street = "", string postalCode = "")
    {
        session.Type(By.Id("Region"), region);
        session.Type(By.Id("Province"), province);
        session.Type(By.Id("CityOrMunicipality"), city);
        session.Type(By.Id("Barangay"), barangay);
        session.Type(By.Id("StreetAddress"), street);
        session.Type(By.Id("PostalCode"), postalCode);
    }

    public void ClearRegionAndPrivateAddress()
    {
        AddressCascadeHelper.SelectOption(session, "region", string.Empty);
        session.WaitVisible(By.Id("StreetAddress")).Clear();
        session.WaitVisible(By.Id("PostalCode")).Clear();
    }

    public void SaveExpectingSuccess()
    {
        session.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Save profile']"));
        session.WaitUntil(
            _ => session.GetStatusMessage()?.Contains("Your profile was saved.", StringComparison.Ordinal) == true,
            "Expected 'Your profile was saved.' confirmation message.");
    }

    public string SaveExpectingError()
    {
        session.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Save profile']"));
        session.WaitUntil(
            d => d.FindElements(By.CssSelector(".validation-summary-errors li, span.field-validation-error, [role='alert']"))
                .Any(e => e.Displayed && !string.IsNullOrWhiteSpace(e.Text)),
            "Expected validation error on Edit profile.");

        return string.Join(" | ", session.Driver
            .FindElements(By.CssSelector(".validation-summary-errors li, span.field-validation-error, [role='alert']"))
            .Where(e => e.Displayed && !string.IsNullOrWhiteSpace(e.Text))
            .Select(e => e.Text.Trim()));
    }

    public PublicProfilePage ClickBackToMyProfile()
    {
        session.ClickAndWaitForReload(By.XPath("//a[normalize-space()='Back to my profile']"));
        session.WaitVisible(By.Id("profile-name"));
        return new PublicProfilePage(session);
    }
}

public sealed class AdopterApplicationsPage(BrowserSession session)
{
    public void Open()
    {
        session.GoTo("/AdoptionApplications");
        session.WaitVisible(By.CssSelector("h1"));
    }

    public IReadOnlyList<string> GetRowsForPet(string petName) =>
        session.Driver.FindElements(By.CssSelector("table tbody tr"))
            .Where(tr => tr.Text.Contains(petName, StringComparison.OrdinalIgnoreCase))
            .Select(tr => tr.Text)
            .ToList();

    public IReadOnlyList<string> GetAllRows() =>
        session.Driver.FindElements(By.CssSelector("table tbody tr"))
            .Select(tr => tr.Text)
            .ToList();

    public void WithdrawFirstPending()
    {
        Open();
        session.ClickAndWaitForReload(By.XPath("(//button[normalize-space()='Cancel application' or normalize-space()='Withdraw'])[1]"));
    }

    public void WithdrawForPet(string petName)
    {
        Open();
        var btn = By.XPath($"//table//tr[contains(., '{petName}')]//button[normalize-space()='Cancel application']");
        session.ClickAndWaitForReload(btn);
    }

    public string? GetOpenChatHrefForPet(string petName)
    {
        Open();
        return session.Driver.FindElements(By.XPath($"//table//tr[contains(., '{petName}')]//a[normalize-space()='Open chat']"))
            .FirstOrDefault()?.GetAttribute("href");
    }

    public ChatConversationPage ClickOpenChatForPet(string petName)
    {
        Open();
        var link = By.XPath($"//table//tr[contains(., '{petName}')]//a[normalize-space()='Open chat']");
        session.ClickAndWaitForReload(link);
        session.WaitVisible(By.Id("chat"));
        return new ChatConversationPage(session);
    }
}

public sealed class BrowseFeedPage(BrowserSession session)
{
    public void Open(string? queryString = null)
    {
        session.GoTo(string.IsNullOrEmpty(queryString) ? "/Pets" : $"/Pets?{queryString.TrimStart('?')}");
        session.WaitVisible(By.Id("browse-title"));
    }

    public string GetHeading() => session.WaitVisible(By.Id("browse-title")).Text.Trim();

    public string GetResultCountLine() => session.WaitVisible(By.CssSelector(".feed-header p[role='status']")).Text.Trim();

    public void SearchFromHeader(string query)
    {
        var previousMain = session.WaitVisible(By.CssSelector("main"));
        session.Type(By.Id("topbar-search-input"), query);
        session.WaitVisible(By.Id("topbar-search-input")).SendKeys(Keys.Enter);
        session.WaitUntil(_ =>
        {
            try
            {
                return !previousMain.Displayed && false;
            }
            catch (StaleElementReferenceException)
            {
                return true;
            }
        }, $"Timed out waiting for header search '{query}' to reload.");
        session.WaitVisible(By.Id("browse-title"));
    }

    public void EnsureFiltersExpanded()
    {
        session.WaitUntil(d => ((IJavaScriptExecutor)d).ExecuteScript("return document.readyState")?.ToString() == "complete");
        var panel = session.WaitExists(By.Id("browse-filters"));
        if (!panel.GetAttribute("class")!.Contains("show", StringComparison.Ordinal))
        {
            session.Click(By.CssSelector("button[data-bs-target='#browse-filters']"));
            session.WaitUntil(d =>
            {
                var current = d.FindElement(By.Id("browse-filters"));
                return current.GetAttribute("class")!.Contains("show", StringComparison.Ordinal)
                    && d.FindElements(By.Id("MinAgeMonths")).Any(e => e.Displayed);
            }, "Timed out waiting for #browse-filters to expand.");
        }
    }

    public IReadOnlyList<string> GetVisibleCardNames() =>
        session.Driver.FindElements(By.CssSelector("article.pet-card .card-title a"))
            .Select(a => a.Text.Trim())
            .ToList();

    public IReadOnlyList<IWebElement> GetCards() =>
        session.Driver.FindElements(By.CssSelector("article.pet-card"));

    public void ClickHeartOnCard(string petName)
    {
        var btn = session.WaitVisible(By.CssSelector($"article.pet-card button[data-pet-name='{petName}']"));
        session.ScrollIntoView(btn);
        var wasPressed = btn.GetAttribute("aria-pressed");
        btn.Click();
        session.WaitUntil(d =>
            d.FindElement(By.CssSelector($"article.pet-card button[data-pet-name='{petName}']")).GetAttribute("aria-pressed") != wasPressed,
            $"Heart state did not toggle for '{petName}'.");
        // saved-pets.js debounces the POST by 350ms before calling /SavedPets/Set.
        Thread.Sleep(700);
    }

    public void ClickQuickFilter(string label)
    {
        var link = By.XPath($"//aside[contains(@class,'feed-rail-start')]//a[contains(normalize-space(), '{label}')]");
        session.ClickAndWaitForReload(link);
        session.WaitVisible(By.CssSelector("main"));
    }

    public void SubmitSearchForm() =>
        session.ClickAndWaitForReload(By.CssSelector("#browse-filters button[type='submit']"));

    public void ClearFilters()
    {
        EnsureFiltersExpanded();
        session.ClickAndWaitForReload(By.CssSelector("#browse-filters a.btn-link"));
    }

    public void ClickNextPage() =>
        session.ClickAndWaitForReload(By.XPath("//nav[@aria-label='Pages']//a[normalize-space()='Next']"));

    public void ClickPreviousPage() =>
        session.ClickAndWaitForReload(By.XPath("//nav[@aria-label='Pages']//a[normalize-space()='Previous']"));

    public bool IsCommunityRailDisplayed() =>
        session.Driver.FindElements(By.CssSelector("aside.feed-rail-end")).Any(e => e.Displayed);

    public string GetCommunityRailText() =>
        session.WaitVisible(By.CssSelector("aside.feed-rail-end")).Text;
}

public sealed class PetGalleryDetailsPage(BrowserSession session)
{
    public void Open(int petId)
    {
        session.GoTo($"/Pets/Details/{petId}");
        session.WaitVisible(By.CssSelector("h1.pet-name"));
    }

    public string GetActiveIndexText() =>
        session.WaitVisible(By.CssSelector("[data-gallery-index]")).Text.Trim();

    public string GetGalleryCountBadgeText() =>
        session.WaitVisible(By.CssSelector(".gallery-count")).Text.Trim();

    public int GetStackDepthAttribute() =>
        int.Parse(session.WaitExists(By.CssSelector("[data-gallery-stack]")).GetAttribute("data-depth")!);

    public int GetStackLayerCount() =>
        session.Driver.FindElements(By.CssSelector(".stack-layer")).Count;

    public string GetActivePhotoSrc() =>
        session.Driver.FindElements(By.CssSelector(".carousel-item.active img.gallery-photo, .gallery-stage > img.gallery-photo"))
            .First().GetAttribute("src")!;

    public void ClickNextAndWait(string expectedIndex)
    {
        session.Click(By.CssSelector("button.gallery-nav-next"));
        session.WaitUntil(_ => GetActiveIndexText() == expectedIndex, $"Expected gallery index '{expectedIndex}'.");
    }

    public void ClickPrevAndWait(string expectedIndex)
    {
        session.Click(By.CssSelector("button.gallery-nav-prev"));
        session.WaitUntil(_ => GetActiveIndexText() == expectedIndex, $"Expected gallery index '{expectedIndex}'.");
    }

    public void ClickThumbnailAndWait(int zeroBasedIndex, string expectedIndex)
    {
        session.Click(By.CssSelector($".gallery-thumbs button[data-bs-slide-to='{zeroBasedIndex}']"));
        session.WaitUntil(_ => GetActiveIndexText() == expectedIndex, $"Expected gallery index '{expectedIndex}'.");
    }

    public int GetActiveThumbnailIndex()
    {
        var thumbs = session.Driver.FindElements(By.CssSelector(".gallery-thumbs button"));
        for (var i = 0; i < thumbs.Count; i++)
        {
            if (thumbs[i].GetAttribute("class")!.Contains("active", StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    public string GetMainText() => session.WaitVisible(By.CssSelector("main")).Text;
}
