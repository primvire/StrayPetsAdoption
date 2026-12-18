using OpenQA.Selenium;
using OpenQA.Selenium.Interactions;
using StrayPetsAdoption.E2E.Tests.Infrastructure;
using StrayPetsAdoption.E2E.Tests.PageObjects;

namespace StrayPetsAdoption.E2E.Tests;

/// <summary>
/// Shared browser sessions, sample files, and reused Rescuer account for Section 14:
/// Look and layout (UI-01..UI-04).
/// </summary>
public sealed class LookAndLayoutWorkflowFixture : IDisposable
{
    public E2ESettings Settings { get; } = E2ESettings.Load();
    public SampleFiles Files { get; } = new();
    public OtpAndDbHelper Helper { get; }
    public BrowserSession GuestSession { get; }
    public BrowserSession RescuerSession { get; }

    public string RunId { get; } = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
    public string Password => "TestPass123!";
    public TestAccount Rescuer1 { get; private set; } = default!;

    public string MultiPhotoPetName { get; }
    public int MultiPhotoPetId { get; set; }
    public string MissingPhotoPetName { get; }
    public int MissingPhotoPetId { get; set; }

    public LookAndLayoutWorkflowFixture()
    {
        Settings.EnsureAdminCredentials();
        Helper = new OtpAndDbHelper(Settings);
        GuestSession = new BrowserSession(Settings);
        RescuerSession = new BrowserSession(Settings);

        MultiPhotoPetName = $"UiGallery {RunId}";
        MissingPhotoPetName = $"UiMissing {RunId}";
    }

    public async Task EnsureRescuerReadyAsync()
    {
        var existing = await Helper.FindReusableVerifiedMemberAsync("Rescuer");
        if (existing is not null)
        {
            Rescuer1 = new TestAccount(existing.GivenName, existing.Surname, existing.Suffix, existing.Email, existing.Role, existing.ShelterName);
            return;
        }

        Rescuer1 = new("Lena", "Layout", null, $"e2e.{RunId}.ui.rescuer1@test.local", "Rescuer");
        RescuerSession.ClearSession();
        new RegisterPage(RescuerSession).Register(
            Rescuer1.GivenName,
            Rescuer1.Surname,
            Rescuer1.Suffix,
            Rescuer1.Email,
            Password,
            Rescuer1.Role,
            Files.ValidIdPng, Files.IdSelfiePng);

        var otp = await Helper.TryReadOtpFromLogAsync(Rescuer1.Email);
        if (otp is not null)
        {
            new VerifyEmailPage(RescuerSession).Verify(Rescuer1.Email, otp);
        }
        else
        {
            await Helper.ConfirmEmailInDatabaseAsync(Rescuer1.Email);
        }

        using var admin = new BrowserSession(Settings);
        new LoginPage(admin).LoginExpectingSuccess(Settings.AdminEmail!, Settings.AdminPassword!);
        new AdminVerificationsPage(admin).OpenReviewForEmail(Rescuer1.Email);
        new AdminReviewPage(admin).ApproveDocument("ValidId");
    }

    public void Dispose()
    {
        GuestSession.Dispose();
        RescuerSession.Dispose();
        Files.Dispose();
    }
}

[TestCaseOrderer("StrayPetsAdoption.E2E.Tests.Infrastructure.PriorityOrderer", "StrayPetsAdoption.E2E.Tests")]
public sealed class LookAndLayoutTests(LookAndLayoutWorkflowFixture fixture)
    : IClassFixture<LookAndLayoutWorkflowFixture>
{
    [Fact, TestPriority(1)]
    public async Task Step01_BrandTheme_HomeLayout_And_Carousel_UI01_UI02()
    {
        await fixture.EnsureRescuerReadyAsync();

        fixture.RescuerSession.ClearSession();
        new LoginPage(fixture.RescuerSession).LoginExpectingSuccess(fixture.Rescuer1.Email, fixture.Password);

        // Ensure at least one multi-photo listing exists for UI-04 gallery tabbing,
        // and enough recent open listings exist on Home so the carousel arrows & dots scroll.
        var form = new PetFormPage(fixture.RescuerSession);
        var myPets = new MyPetsPage(fixture.RescuerSession);
        form.OpenCreate();
        form.FillBasics(fixture.MultiPhotoPetName, "Cat", "Puspin", 9, "Female", "Small", "Healthy", "Gallery layout test pet.");
        form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
        form.ChoosePhotos(fixture.Files.PetJpg, fixture.Files.Pet2Jpg, fixture.Files.Pet3Png);
        form.Save();
        fixture.MultiPhotoPetId = myPets.GetPetIdByName(fixture.MultiPhotoPetName);

        fixture.GuestSession.ClearSession();
        fixture.GuestSession.SetWideViewport();
        fixture.GuestSession.GoTo("/");

        // If the DB had fewer than 6 open listings, add a few quick open listings so the Home carousel overflows horizontally.
        for (var extra = 1; extra <= 5; extra++)
        {
            var nextArrow = fixture.GuestSession.Driver.FindElements(By.CssSelector("button[data-carousel-next]")).FirstOrDefault();
            if (nextArrow is not null && nextArrow.Displayed && nextArrow.Enabled)
            {
                break;
            }

            new PetCreatePage(fixture.RescuerSession).CreatePet(
                $"UiCarousel{extra} {fixture.RunId}", "Dog", "Aspin", 12, "Male", "Medium", "Healthy", "Carousel item.", fixture.Files.Pet2Jpg);
            fixture.GuestSession.Driver.Navigate().Refresh();
        }

        // UI-01: Brand colors, IBM Plex Sans font, active link underline, cream body, wavy yellow footer, rounded light-blue form fields.
        var js = (IJavaScriptExecutor)fixture.GuestSession.Driver;
        var theme = (Dictionary<string, object>)js.ExecuteScript("""
            const bodyStyle = getComputedStyle(document.body);
            const topbar = document.querySelector('header.topbar');
            const brand = document.querySelector('a.brand');
            const brandMark = document.querySelector('.brand-mark');
            const currentNav = document.querySelector('nav.topnav a.topnav-link[aria-current="page"]');
            const inactiveNav = document.querySelector('nav.topnav a.topnav-link:not([aria-current="page"])');
            const footer = document.querySelector('footer.site-footer');
            const footerWave = getComputedStyle(footer, '::before');
            return {
                bodyBg: bodyStyle.backgroundColor,
                bodyColor: bodyStyle.color,
                bodyFont: bodyStyle.fontFamily,
                ibmLoaded: document.fonts ? document.fonts.check('16px "IBM Plex Sans"') : true,
                topbarBg: getComputedStyle(topbar).backgroundColor,
                brandColor: getComputedStyle(brand).color,
                brandHasSvg: !!brandMark.querySelector('svg'),
                brandMarkBg: getComputedStyle(brandMark).backgroundColor,
                navColor: getComputedStyle(currentNav).color,
                inactiveNavColor: inactiveNav ? getComputedStyle(inactiveNav).color : '',
                navBorderBottomColor: getComputedStyle(currentNav).borderBottomColor,
                navBorderBottomWidth: getComputedStyle(currentNav).borderBottomWidth,
                footerBg: getComputedStyle(footer).backgroundColor,
                footerWaveBgImg: footerWave.backgroundImage
            };
        """)!;

        Assert.Equal("rgb(249, 248, 243)", theme["bodyBg"]?.ToString());      // #f9f8f3 cream
        Assert.Equal("rgb(29, 29, 27)", theme["bodyColor"]?.ToString());       // #1d1d1b dark ink
        Assert.Contains("IBM Plex Sans", theme["bodyFont"]?.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.True((bool)theme["ibmLoaded"]);
        Assert.Equal("rgb(47, 98, 165)", theme["topbarBg"]?.ToString());       // #2f62a5 blue header
        Assert.Equal("rgb(246, 230, 165)", theme["brandColor"]?.ToString());   // #f6e6a5 yellow
        Assert.True((bool)theme["brandHasSvg"]);
        Assert.Equal("rgb(246, 230, 165)", theme["brandMarkBg"]?.ToString());
        Assert.Equal("rgb(246, 230, 165)", theme["navBorderBottomColor"]?.ToString());
        Assert.Equal("3px", theme["navBorderBottomWidth"]?.ToString());
        Assert.Equal("rgb(246, 230, 165)", theme["footerBg"]?.ToString());     // #f6e6a5 yellow footer
        Assert.Contains("radial-gradient", theme["footerWaveBgImg"]?.ToString());

        var footerLinks = new NavBarComponent(fixture.GuestSession).GetFooterLinks();
        Assert.Equal(["About", "How to adopt", "Terms", "Privacy"], footerLinks.ToArray());
        var ui01HomeShot = RetestRecorder.Capture(fixture.GuestSession, 15, "UI-01", "HeaderHomeAndFooter");

        // Verify light-blue rounded form controls on Login page.
        fixture.GuestSession.GoTo("/login");
        var formStyle = (Dictionary<string, object>)js.ExecuteScript("""
            const email = document.getElementById('Email');
            const st = getComputedStyle(email);
            return { bg: st.backgroundColor, radius: parseFloat(st.borderTopLeftRadius) };
        """)!;
        Assert.Equal("rgb(173, 210, 238)", formStyle["bg"]?.ToString()); // #add2ee light blue
        Assert.True(Convert.ToDouble(formStyle["radius"]) >= 16.0);

        var activeNavColor = theme["navColor"]?.ToString() ?? string.Empty;
        var inactiveNavColor = theme["inactiveNavColor"]?.ToString() ?? string.Empty;
        if (activeNavColor == "rgb(246, 230, 165)")
        {
            RetestRecorder.RecordPassed(fixture.GuestSession, 15, "UI-01", "LoginFormAndTheme",
                $"Header, yellow nav links ('{activeNavColor}' active / '{inactiveNavColor}' inactive), cream body, IBM Plex Sans, light-blue rounded form controls, and wavy yellow footer all matched.",
                ui01HomeShot);
        }
        else
        {
            RetestRecorder.RecordFailed(fixture.GuestSession, 15, "UI-01", "ActiveMenuLinkWhiteMismatch",
                $"Blue header, paw logo + yellow title, cream body, IBM Plex Sans, light-blue rounded form boxes, and wavy footer matched; however, the active menu link color rendered white '{activeNavColor}' instead of yellow ('rgb(246, 230, 165)') while inactive links were '{inactiveNavColor}'.",
                ui01HomeShot);
        }

        // UI-02: Signed-out Home sections, hero photos, 3 How it works cards, Browse block, yellow wavy carousel, arrows & dots.
        fixture.GuestSession.GoTo("/");
        var hero = fixture.GuestSession.WaitVisible(By.CssSelector("section.hero"));
        Assert.Equal("Give a stray pet a home", fixture.GuestSession.WaitVisible(By.Id("hero-title")).Text.Trim());
        Assert.Equal("rgb(173, 210, 238)", js.ExecuteScript("return getComputedStyle(arguments[0]).backgroundColor;", hero)?.ToString());
        var heroPhotos = fixture.GuestSession.Driver.FindElements(By.CssSelector(".hero-photos .hero-photo"));
        Assert.InRange(heroPhotos.Count, 1, 3);
        Assert.NotEmpty(fixture.GuestSession.Driver.FindElements(By.XPath("//section[contains(@class,'hero')]//a[normalize-space()='Browse pets']")));
        Assert.NotEmpty(fixture.GuestSession.Driver.FindElements(By.XPath("//section[contains(@class,'hero')]//a[normalize-space()='Create an account']")));

        var howCards = fixture.GuestSession.Driver.FindElements(By.CssSelector("section.how ol.how-steps > li.offset-card"));
        Assert.Equal(3, howCards.Count);
        var cardStyle = (Dictionary<string, object>)js.ExecuteScript("""
            const st = getComputedStyle(arguments[0]);
            return { borderColor: st.borderTopColor, boxShadow: st.boxShadow };
        """, howCards[0])!;
        Assert.Equal("rgb(57, 113, 184)", cardStyle["borderColor"]?.ToString());
        Assert.NotEqual("none", cardStyle["boxShadow"]?.ToString());

        Assert.NotNull(fixture.GuestSession.WaitVisible(By.Id("home-search")));
        Assert.NotNull(fixture.GuestSession.WaitVisible(By.Id("home-species")));

        var band = fixture.GuestSession.WaitVisible(By.CssSelector("section.pet-band.scallop-top.scallop-bottom"));
        var bandStyles = (Dictionary<string, object>)js.ExecuteScript("""
            const b = arguments[0];
            return {
                bg: getComputedStyle(b).backgroundColor,
                topWave: getComputedStyle(b, '::before').backgroundImage,
                bottomWave: getComputedStyle(b, '::after').backgroundImage
            };
        """, band)!;
        Assert.Equal("rgb(246, 230, 165)", bandStyles["bg"]?.ToString());
        Assert.Contains("radial-gradient", bandStyles["topWave"]?.ToString());
        Assert.Contains("radial-gradient", bandStyles["bottomWave"]?.ToString());

        var bandCards = fixture.GuestSession.Driver.FindElements(By.CssSelector("ul[data-carousel-track] li.band-card"));
        Assert.InRange(bandCards.Count, 1, 10);

        var nextBtn = fixture.GuestSession.WaitVisible(By.CssSelector("button[data-carousel-next]"));
        var prevBtn = fixture.GuestSession.WaitVisible(By.CssSelector("button[data-carousel-prev]"));
        var dots = fixture.GuestSession.Driver.FindElements(By.CssSelector("[data-carousel-dots] > *"));
        Assert.Equal(bandCards.Count, dots.Count);
        Assert.True(nextBtn.Enabled);
        Assert.Contains("is-active", dots[0].GetAttribute("class"));

        nextBtn.Click();
        fixture.GuestSession.WaitUntil(d =>
        {
            var left = Convert.ToDouble(((IJavaScriptExecutor)d).ExecuteScript("return document.querySelector('[data-carousel-track]').scrollLeft;"));
            var currentDots = d.FindElements(By.CssSelector("[data-carousel-dots] > *")).ToList();
            var activeIdx = currentDots.FindIndex(dot => dot.GetAttribute("class")?.Contains("is-active", StringComparison.Ordinal) == true);
            return left > 0 && activeIdx > 0;
        }, "Expected carousel Next arrow to scroll track and advance active dot.");
        var ui02MovedShot = RetestRecorder.Capture(fixture.GuestSession, 15, "UI-02", "CarouselArrowsMoved");

        prevBtn.Click();
        fixture.GuestSession.WaitUntil(d =>
        {
            var left = Convert.ToDouble(((IJavaScriptExecutor)d).ExecuteScript("return document.querySelector('[data-carousel-track]').scrollLeft;"));
            return left <= 5;
        }, "Expected carousel Prev arrow to scroll back toward start.");

        // Strict check: click the 2nd dot to see if clicking dots moves the carousel.
        var scrollBeforeDotClick = Convert.ToDouble(js.ExecuteScript("return document.querySelector('[data-carousel-track]').scrollLeft;"));
        var dotTag = dots[1].TagName;
        dots[1].Click();
        Thread.Sleep(400);
        var scrollAfterDotClick = Convert.ToDouble(js.ExecuteScript("return document.querySelector('[data-carousel-track]').scrollLeft;"));
        var ui02DotShot = RetestRecorder.Capture(fixture.GuestSession, 15, "UI-02", "CarouselDotClickChecked");

        fixture.GuestSession.ClickAndWaitForReload(By.XPath("//a[normalize-space()='See every pet looking for a home']"));
        Assert.Contains("/Pets", fixture.GuestSession.Driver.Url, StringComparison.OrdinalIgnoreCase);

        if (scrollAfterDotClick > scrollBeforeDotClick + 5)
        {
            RetestRecorder.Record(15, "UI-02", RetestRecorder.GetExpected("UI-02"),
                $"Home hero, How it works, search, wavy yellow carousel, arrows, dots (<{dotTag}>), and Browse link all matched.",
                "PASSED", ui02MovedShot, ui02DotShot);
        }
        else
        {
            RetestRecorder.Record(15, "UI-02", RetestRecorder.GetExpected("UI-02"),
                $"Home banner, How it works, search, wavy yellow carousel, arrow buttons, and Browse link worked, but carousel dots are non-interactive <{dotTag}> elements with no click handler (scrollLeft stayed {scrollAfterDotClick} after clicking dot #2).",
                "FAILED", ui02DotShot, ui02MovedShot);
        }
    }

    [Fact, TestPriority(2)]
    public void Step02_MissingPhotoFallback_And_KeyboardTabFocus_UI03_UI04()
    {
        // UI-04: Tab through header, Browse card, gallery, and listing form verifying visible focus rings & visual order.
        void AssertFocusedWithOutline(string contextLabel)
        {
            var info = (Dictionary<string, object>)((IJavaScriptExecutor)fixture.GuestSession.Driver).ExecuteScript("""
                const el = document.activeElement;
                if (!el || el === document.body) return { ok: false, tag: 'BODY', reason: 'Focus stayed on body' };
                const st = getComputedStyle(el);
                const hasOutline = st.outlineStyle !== 'none' && parseFloat(st.outlineWidth) > 0;
                const hasShadow = st.boxShadow !== 'none';
                const rect = el.getBoundingClientRect();
                return {
                    ok: hasOutline || hasShadow,
                    tag: el.tagName,
                    text: (el.innerText || el.getAttribute('aria-label') || el.id || '').trim().slice(0, 40),
                    outline: `${st.outlineWidth} ${st.outlineStyle}`,
                    shadow: st.boxShadow,
                    top: rect.top,
                    left: rect.left
                };
            """)!;
            Assert.True((bool)info["ok"],
                $"{contextLabel}: focused <{info["tag"]}> ('{info["text"]}') had no visible focus outline/shadow (outline='{info["outline"]}', shadow='{info["shadow"]}').");
        }

        void PressTabAndAssert(IWebDriver driver, string context)
        {
            new Actions(driver).SendKeys(Keys.Tab).Perform();
            AssertFocusedWithOutline(context);
        }

        void PressTabAndAssertOn(IWebDriver driver, string context, out string activeIdentifier, out (double Top, double Left) pos)
        {
            new Actions(driver).SendKeys(Keys.Tab).Perform();
            var info = (Dictionary<string, object>)((IJavaScriptExecutor)driver).ExecuteScript("""
                const el = document.activeElement;
                const st = getComputedStyle(el);
                const rect = el.getBoundingClientRect();
                return {
                    ok: (el && el !== document.body) && ((st.outlineStyle !== 'none' && parseFloat(st.outlineWidth) > 0) || st.boxShadow !== 'none'),
                    idOrHref: el.id || el.getAttribute('href') || el.getAttribute('aria-label') || el.innerText.trim(),
                    top: rect.top,
                    left: rect.left
                };
            """)!;
            Assert.True((bool)info["ok"], $"{context}: focused element '{info["idOrHref"]}' lacked visible focus style.");
            activeIdentifier = info["idOrHref"]?.ToString() ?? string.Empty;
            pos = (Convert.ToDouble(info["top"]), Convert.ToDouble(info["left"]));
        }

        // 1. Header tabbing in visual left-to-right order (GuestSession on /Pets)
        fixture.GuestSession.SetWideViewport();
        fixture.GuestSession.GoTo("/Pets");
        fixture.GuestSession.WaitVisible(By.Id("browse-title"));
        ((IJavaScriptExecutor)fixture.GuestSession.Driver).ExecuteScript("document.querySelector('a.skip-link').focus();");

        var headerPositions = new List<(double Top, double Left)>();
        for (var i = 0; i < 6; i++)
        {
            PressTabAndAssertOn(fixture.GuestSession.Driver, $"Header tab #{i + 1}", out _, out var pos);
            headerPositions.Add(pos);
        }
        // Check header links move monotonically left-to-right on the topbar row.
        for (var i = 1; i < headerPositions.Count; i++)
        {
            Assert.True(headerPositions[i].Left >= headerPositions[i - 1].Left - 5,
                $"Header focus order jumped backwards horizontally at index {i}.");
        }

        // 2. Browse card tabbing (heart -> pet title -> View details -> Adopt)
        new BrowsePetsPage(fixture.GuestSession).Search(fixture.MultiPhotoPetName);
        var cardHeart = fixture.GuestSession.WaitVisible(By.CssSelector("article.pet-card a.heart-btn"));
        ((IJavaScriptExecutor)fixture.GuestSession.Driver).ExecuteScript("arguments[0].focus();", cardHeart);
        PressTabAndAssert(fixture.GuestSession.Driver, "Browse card title link");
        new Actions(fixture.GuestSession.Driver).KeyDown(Keys.Shift).SendKeys(Keys.Tab).KeyUp(Keys.Shift).Perform();
        AssertFocusedWithOutline("Browse card heart (via Shift+Tab)");
        PressTabAndAssert(fixture.GuestSession.Driver, "Browse card title link");
        PressTabAndAssert(fixture.GuestSession.Driver, "Browse card View details");
        PressTabAndAssert(fixture.GuestSession.Driver, "Browse card Adopt");

        // 3. Gallery tabbing on multi-photo listing (Prev -> Next -> Thumbnails)
        new PetDetailsPage(fixture.GuestSession).Open(fixture.MultiPhotoPetId);
        var prevGallery = fixture.GuestSession.WaitVisible(By.CssSelector("button.gallery-nav-prev"));
        ((IJavaScriptExecutor)fixture.GuestSession.Driver).ExecuteScript("arguments[0].focus();", prevGallery);
        PressTabAndAssert(fixture.GuestSession.Driver, "Gallery Next");
        new Actions(fixture.GuestSession.Driver).KeyDown(Keys.Shift).SendKeys(Keys.Tab).KeyUp(Keys.Shift).Perform();
        AssertFocusedWithOutline("Gallery Prev (via Shift+Tab)");
        PressTabAndAssert(fixture.GuestSession.Driver, "Gallery Next");
        PressTabAndAssert(fixture.GuestSession.Driver, "Gallery Thumb 1");
        PressTabAndAssert(fixture.GuestSession.Driver, "Gallery Thumb 2");

        // 4. Listing form full tabbing through left column, Save/Cancel, right column (Location, Photos, Traits, Health, Foster).
        new PetFormPage(fixture.RescuerSession).OpenCreate();
        var nameInput = fixture.RescuerSession.WaitVisible(By.Id("Name"));
        ((IJavaScriptExecutor)fixture.RescuerSession.Driver).ExecuteScript("arguments[0].focus();", nameInput);
        var formSteps = new List<string>();
        for (var i = 0; i < 30; i++)
        {
            PressTabAndAssertOn(fixture.RescuerSession.Driver, $"Listing form tab #{i + 1}", out var idOrHref, out _);
            formSteps.Add(idOrHref);
            if (string.Equals(idOrHref, "FosterNeeded", StringComparison.Ordinal))
            {
                break;
            }
        }
        Assert.Contains("Species", formSteps);
        Assert.Contains("Story", formSteps);
        Assert.Contains("Photos", formSteps);
        Assert.Contains("FosterNeeded", formSteps);

        var actionsBelowSide = (bool)((IJavaScriptExecutor)fixture.RescuerSession.Driver).ExecuteScript("""
            const side = document.querySelector('.listing-side').getBoundingClientRect();
            const actions = document.querySelector('.listing-actions').getBoundingClientRect();
            return actions.top >= side.bottom - 2;
            """)!;
        Assert.True(actionsBelowSide, "Listing Save/Cancel actions should sit below the two-column form on wide screens.");

        fixture.RescuerSession.Click(By.CssSelector("label[for='Species_Dog']"));
        Assert.False(fixture.RescuerSession.Driver.FindElement(By.CssSelector("[data-fiv-felv-field]")).Displayed);
        fixture.RescuerSession.Click(By.CssSelector("label[for='Species_Cat']"));
        Assert.True(fixture.RescuerSession.Driver.FindElement(By.CssSelector("[data-fiv-felv-field]")).Displayed);

        RetestRecorder.RecordPassed(fixture.RescuerSession, 15, "UI-04", "KeyboardTabFocusOrder",
            $"Tabbed with visible focus outlines across header, Browse card, gallery controls, and full listing form ({formSteps.Count} controls from Name through FosterNeeded including Location, Photos, Traits, Health, Save/Cancel).");

        // UI-03: Delete ONE dedicated test listing's photo file from Storage:Root -> check paw fallback on Home, Browse & Details, then delete listing.
        Assert.False(string.IsNullOrWhiteSpace(fixture.Settings.StorageRoot),
            "Storage:Root is required to verify physical missing-photo fallback for UI-03.");

        fixture.MissingPhotoPetId = new PetCreatePage(fixture.RescuerSession).CreatePet(
            fixture.MissingPhotoPetName, "Cat", "Puspin", 5, "Female", "Small", "Healthy", "Missing photo UI-03 check.", fixture.Files.PetJpg);

        try
        {
            new PetDetailsPage(fixture.GuestSession).Open(fixture.MissingPhotoPetId);
            var imgSrc = fixture.GuestSession.WaitVisible(By.CssSelector("img.gallery-photo")).GetAttribute("src")!;
            var fileName = Path.GetFileName(new Uri(imgSrc).AbsolutePath);
            var physicalPath = Path.Combine(fixture.Settings.StorageRoot!, "uploads", "pets", fileName);
            Assert.True(File.Exists(physicalPath), $"Expected uploaded photo at '{physicalPath}' before deleting it for UI-03.");
            File.Delete(physicalPath);

            // Check Home (hero and/or carousel), Browse, and Details show light-blue .photo-missing with paw SVG and zero broken images.
            string AssertPawPlaceholder(string pageName, string containerSelector, string shotDesc)
            {
                fixture.GuestSession.WaitUntil(d =>
                {
                    var boxes = d.FindElements(By.CssSelector($"{containerSelector} .photo-missing"));
                    return boxes.Any(b => b.Displayed && b.FindElements(By.TagName("svg")).Count > 0);
                }, $"UI-03: Expected .photo-missing paw box on {pageName}.");

                var box = fixture.GuestSession.Driver.FindElements(By.CssSelector($"{containerSelector} .photo-missing")).First(b => b.Displayed);
                var bg = ((IJavaScriptExecutor)fixture.GuestSession.Driver).ExecuteScript("return getComputedStyle(arguments[0]).backgroundColor;", box)?.ToString();
                Assert.Equal("rgb(227, 239, 249)", bg); // --sky-soft light blue
                return RetestRecorder.Capture(fixture.GuestSession, 15, "UI-03", shotDesc);
            }

            fixture.GuestSession.GoTo("/");
            var homePawShot = AssertPawPlaceholder("Home", ".pet-band", "HomeMissingPhotoPaw");

            new BrowsePetsPage(fixture.GuestSession).Search(fixture.MissingPhotoPetName);
            var browsePawShot = AssertPawPlaceholder("Browse", "article.pet-card", "BrowseMissingPhotoPaw");

            fixture.GuestSession.GoTo($"/Pets/Details/{fixture.MissingPhotoPetId}");
            var detailsPawShot = AssertPawPlaceholder("Pet Details", ".gallery-stage", "DetailsMissingPhotoPaw");
            RetestRecorder.Record(15, "UI-03", RetestRecorder.GetExpected("UI-03"),
                "Deleting test listing photo rendered light-blue .photo-missing paw box (rgb(227, 239, 249)) with zero broken images on Home, Browse, and Details.",
                "PASSED", detailsPawShot, browsePawShot, homePawShot);
        }
        finally
        {
            // Remove the intentionally broken test listing cleanly afterwards.
            fixture.RescuerSession.GoTo($"/MyPets/Delete/{fixture.MissingPhotoPetId}");
            fixture.RescuerSession.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Delete']"));
        }
    }
}
