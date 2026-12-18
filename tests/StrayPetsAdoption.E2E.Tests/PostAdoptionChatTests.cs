using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;
using StrayPetsAdoption.E2E.Tests.PageObjects;

namespace StrayPetsAdoption.E2E.Tests;

/// <summary>
/// Shared browser sessions, sample files, and per-run identities for Section 10:
/// Post-adoption chat (CHT-01..CHT-15). Keeps at most 3 concurrent Chrome sessions open.
/// </summary>
public sealed class PostAdoptionChatWorkflowFixture : IDisposable
{
    public E2ESettings Settings { get; } = E2ESettings.Load();
    public SampleFiles Files { get; } = new();
    public OtpAndDbHelper Helper { get; }
    public BrowserSession Rescuer1Session { get; }
    public BrowserSession Adopter1Session { get; }
    public BrowserSession UtilitySession { get; }

    public string RunId { get; } = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
    public string Password => "TestPass123!";

    public TestAccount Rescuer1 { get; }
    public TestAccount Rescuer2 { get; }
    public TestAccount Adopter1 { get; }
    public TestAccount Adopter2 { get; }

    public string Rescuer1UserId { get; set; } = string.Empty;
    public int Pet1Id { get; set; }
    public int Pet2Id { get; set; }
    public int PetLegacyId { get; set; }
    public string Pet1Name { get; }
    public string Pet2Name { get; }
    public string PetLegacyName { get; }

    public int Conv1Id { get; set; }
    public int Conv2Id { get; set; }
    public string? UploadedChatPhotoUrl { get; set; }

    public PostAdoptionChatWorkflowFixture()
    {
        Settings.EnsureAdminCredentials();
        Helper = new OtpAndDbHelper(Settings);
        Rescuer1Session = new BrowserSession(Settings);
        Adopter1Session = new BrowserSession(Settings);
        UtilitySession = new BrowserSession(Settings);

        Rescuer1 = new("Carlos", "Mabini", null, $"e2e.{RunId}.cht.rescuer1@test.local", "Rescuer");
        Rescuer2 = new("Sofia", "Mendoza", null, $"e2e.{RunId}.cht.rescuer2@test.local", "Rescuer");
        Adopter1 = new("Bea", "Alonzo", null, $"e2e.{RunId}.cht.adopter1@test.local", "Adopter");
        Adopter2 = new("Gino", "Salvador", null, $"e2e.{RunId}.cht.adopter2@test.local", "Adopter");

        Pet1Name = $"ChatDog {RunId}";
        Pet2Name = $"ChatCat {RunId}";
        PetLegacyName = $"LegacyAdopt {RunId}";
    }

    public async Task RegisterAndConfirmAsync(BrowserSession session, TestAccount account)
    {
        session.ClearSession();
        new RegisterPage(session).Register(
            account.GivenName,
            account.Surname,
            account.Suffix,
            account.Email,
            Password,
            account.Role,
            Files.ValidIdPng, Files.IdSelfiePng);

        var otp = await Helper.TryReadOtpFromLogAsync(account.Email);
        if (otp is not null)
        {
            new VerifyEmailPage(session).Verify(account.Email, otp);
        }
        else
        {
            await Helper.ConfirmEmailInDatabaseAsync(account.Email);
        }
    }

    public static string ExtractLastPathSegment(string url) =>
        new Uri(url).AbsolutePath.TrimEnd('/').Split('/').Last();

    public void Dispose()
    {
        Rescuer1Session.Dispose();
        Adopter1Session.Dispose();
        UtilitySession.Dispose();
        Files.Dispose();
    }
}

[TestCaseOrderer("StrayPetsAdoption.E2E.Tests.Infrastructure.PriorityOrderer", "StrayPetsAdoption.E2E.Tests")]
public sealed class PostAdoptionChatTests(PostAdoptionChatWorkflowFixture fixture)
    : IClassFixture<PostAdoptionChatWorkflowFixture>
{
    private const string WelcomeText =
        "Congratulations on the adoption! Use this chat to arrange the handover: agree on a day, time and a safe, " +
        "public meeting place, and ask about food, vaccinations and medicines. Never send money before you meet.";

    [Fact, TestPriority(1)]
    public async Task Step01_ApprovalLinks_Permissions_Header_Tip_QuickReplies_And_RichText_CHT01_To_CHT06()
    {
        await fixture.RegisterAndConfirmAsync(fixture.Rescuer1Session, fixture.Rescuer1);
        await fixture.RegisterAndConfirmAsync(fixture.Adopter1Session, fixture.Adopter1);
        await fixture.RegisterAndConfirmAsync(fixture.UtilitySession, fixture.Rescuer2);
        await fixture.RegisterAndConfirmAsync(fixture.UtilitySession, fixture.Adopter2);

        // Admin approves ValidIds for all 4 accounts.
        fixture.UtilitySession.ClearSession();
        new LoginPage(fixture.UtilitySession).LoginExpectingSuccess(fixture.Settings.AdminEmail!, fixture.Settings.AdminPassword!);
        var queue = new AdminVerificationsPage(fixture.UtilitySession);
        var review = new AdminReviewPage(fixture.UtilitySession);
        foreach (var email in new[] { fixture.Rescuer1.Email, fixture.Rescuer2.Email, fixture.Adopter1.Email, fixture.Adopter2.Email })
        {
            queue.OpenReviewForEmail(email);
            review.ApproveDocument("ValidId");
        }

        // Rescuer1 logs in and creates Pet1 and PetLegacy.
        fixture.Rescuer1Session.ClearSession();
        new LoginPage(fixture.Rescuer1Session).LoginExpectingSuccess(fixture.Rescuer1.Email, fixture.Password);
        new NavBarComponent(fixture.Rescuer1Session).OpenMyProfile();
        fixture.Rescuer1UserId = PostAdoptionChatWorkflowFixture.ExtractLastPathSegment(fixture.Rescuer1Session.Driver.Url);

        fixture.Pet1Id = new PetCreatePage(fixture.Rescuer1Session).CreatePet(
            fixture.Pet1Name, "Dog", "Aspin", 12, "Male", "Medium", "Healthy", "Pet 1 for chat E2E.", fixture.Files.PetJpg);
        fixture.PetLegacyId = new PetCreatePage(fixture.Rescuer1Session).CreatePet(
            fixture.PetLegacyName, "Cat", "Puspin", 10, "Female", "Small", "Healthy", "Legacy backfill check.", fixture.Files.Pet3Png);

        // Rescuer2 creates Pet2 via UtilitySession.
        fixture.UtilitySession.ClearSession();
        new LoginPage(fixture.UtilitySession).LoginExpectingSuccess(fixture.Rescuer2.Email, fixture.Password);
        fixture.Pet2Id = new PetCreatePage(fixture.UtilitySession).CreatePet(
            fixture.Pet2Name, "Cat", "Puspin", 8, "Female", "Small", "Healthy", "Pet 2 for multi-chat inbox.", fixture.Files.Pet2Jpg);

        // Adopter1 applies for Pet1 (Pending initially); Adopter2 applies for Pet1 (Rejected) and Pet2 (Withdrawn).
        fixture.Adopter1Session.ClearSession();
        new LoginPage(fixture.Adopter1Session).LoginExpectingSuccess(fixture.Adopter1.Email, fixture.Password);
        new ApplyPage(fixture.Adopter1Session).SubmitApplication(fixture.Pet1Id, "Applying as Adopter 1 for Pet1.");

        fixture.UtilitySession.ClearSession();
        new LoginPage(fixture.UtilitySession).LoginExpectingSuccess(fixture.Adopter2.Email, fixture.Password);
        new ApplyPage(fixture.UtilitySession).SubmitApplication(fixture.Pet1Id, "Applying as Adopter 2 for Pet1.");
        new ApplyPage(fixture.UtilitySession).SubmitApplication(fixture.Pet2Id, "Applying as Adopter 2 to withdraw.");

        var a1Apps = new AdopterApplicationsPage(fixture.Adopter1Session);
        var a2Apps = new AdopterApplicationsPage(fixture.UtilitySession);
        var ownerReviews = new ApplicationReviewsPage(fixture.Rescuer1Session);

        // CHT-02: No Open chat button on pending, rejected, or withdrawn applications.
        Assert.Null(a1Apps.GetOpenChatHrefForPet(fixture.Pet1Name));
        ownerReviews.Open(fixture.Pet1Id);
        Assert.Null(ownerReviews.GetOpenChatHrefForApplicant(fixture.Adopter1.FullName));

        ownerReviews.RejectForApplicant(fixture.Adopter2.FullName);
        Assert.Null(ownerReviews.GetOpenChatHrefForApplicant(fixture.Adopter2.FullName));
        Assert.Null(a2Apps.GetOpenChatHrefForPet(fixture.Pet1Name));

        a2Apps.WithdrawForPet(fixture.Pet2Name);
        Assert.Null(a2Apps.GetOpenChatHrefForPet(fixture.Pet2Name));

        // CHT-01: Rescuer 1 approves Adopter 1 -> Open chat appears for both and opens the same chat.
        ownerReviews.Open(fixture.Pet1Id);
        ownerReviews.ApproveForApplicant(fixture.Adopter1.FullName);
        var ownerChatHref = ownerReviews.GetOpenChatHrefForApplicant(fixture.Adopter1.FullName);
        var adopterChatHref = a1Apps.GetOpenChatHrefForPet(fixture.Pet1Name);
        Assert.NotNull(ownerChatHref);
        Assert.NotNull(adopterChatHref);
        Assert.Equal(new Uri(ownerChatHref!).AbsolutePath, new Uri(adopterChatHref!).AbsolutePath);

        fixture.Conv1Id = int.Parse(PostAdoptionChatWorkflowFixture.ExtractLastPathSegment(adopterChatHref));

        string? approvalEmailShot = null;
        if (fixture.Helper.CanReadOtpFromLog && await fixture.Helper.HasDevFallbackEmailsInLogAsync())
        {
            var approvalEmails = await fixture.Helper.ReadLoggedEmailsAsync(
                fixture.Adopter1.Email,
                $"Your application to adopt {fixture.Pet1Name} was approved");
            Assert.NotEmpty(approvalEmails);
            Assert.Contains("Open the chat", approvalEmails[^1].Body);
            Assert.Contains($"/Messages/{fixture.Conv1Id}", approvalEmails[^1].Body);
            approvalEmailShot = RetestRecorder.CaptureTextInNewTab(fixture.Adopter1Session, 10, "CHT-01", "ApprovalEmailLogged",
                "Logged Approval Email (CHT-01)", $"To: {fixture.Adopter1.Email}\nSubject: {approvalEmails[^1].Subject}\n\n{approvalEmails[^1].Body}");
        }

        if (approvalEmailShot is not null)
        {
            RetestRecorder.RecordPassed(fixture.Adopter1Session, 10, "CHT-01", "ApprovalOpenChatLinks",
                $"Adopter 1's approval email contained 'Open the chat' linking to /Messages/{fixture.Conv1Id}, and Open chat appears on both My applications and Applications pointing to the same chat.",
                approvalEmailShot);
        }
        else
        {
            RetestRecorder.RecordFailed(fixture.Adopter1Session, 10, "CHT-01", "ApprovalOpenChatLinks",
                $"Open chat buttons appear on both My applications and Applications pointing to /Messages/{fixture.Conv1Id}, but approval email content was not captured in dev fallback log.");
        }

        // CHT-02 (access check): Adopter 2 opens the chat address directly -> "Page not found".
        fixture.UtilitySession.GoTo($"/Messages/{fixture.Conv1Id}");
        Assert.Equal("Page not found", fixture.UtilitySession.WaitVisible(By.CssSelector("h1")).Text.Trim());
        RetestRecorder.RecordPassed(fixture.UtilitySession, 10, "CHT-02", "OutsiderChatPageNotFound",
            "Pending/rejected/withdrawn rows show no Open chat button, and outsider Adopter 2 visiting chat URL receives 'Page not found'.");

        // CHT-03: Open chat -> top card with pet photo, pet name, other member name opening their profile,
        // welcome message, and dismissible Safe handover tip that stays closed after reload.
        var a1Chat = a1Apps.ClickOpenChatForPet(fixture.Pet1Name);
        Assert.Equal(fixture.Pet1Name, a1Chat.GetHeaderTitle());
        Assert.NotNull(a1Chat.GetHeaderPetPhotoSrc());
        Assert.True(a1Chat.HeaderPetPhotoLoaded());
        Assert.Contains(WelcomeText, a1Chat.GetMessagesText());
        Assert.True(a1Chat.IsHandoverTipVisible());
        var tipVisibleShot = RetestRecorder.Capture(fixture.Adopter1Session, 10, "CHT-03", "ChatHeaderAndTipVisible");

        var counterpartProfile = a1Chat.ClickCounterpartProfile();
        Assert.EndsWith($"/Profile/Details/{fixture.Rescuer1UserId}", fixture.Adopter1Session.Driver.Url, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(fixture.Rescuer1.FullName, counterpartProfile.GetProfileName());

        a1Chat.Open(fixture.Conv1Id);
        var stickyClearsTopbar = (bool)((IJavaScriptExecutor)fixture.Adopter1Session.Driver).ExecuteScript("""
            const topbar = document.querySelector('header.topbar');
            const sticky = document.querySelector('#chat .sticky-top');
            return topbar && sticky && parseFloat(getComputedStyle(sticky).top) >= topbar.getBoundingClientRect().height;
            """)!;
        Assert.True(stickyClearsTopbar, "Sticky chat header must sit below the fixed topbar.");

        fixture.Adopter1Session.ClickAndWaitForReload(By.CssSelector("#chat h1 a"));
        Assert.Contains($"/Pets/Details/{fixture.Pet1Id}", fixture.Adopter1Session.Driver.Url, StringComparison.OrdinalIgnoreCase);

        a1Chat.Open(fixture.Conv1Id);
        a1Chat.DismissHandoverTip();
        fixture.Adopter1Session.Driver.Navigate().Refresh();
        fixture.Adopter1Session.WaitVisible(By.Id("chat"));
        Assert.False(a1Chat.IsHandoverTipVisible());
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 10, "CHT-03", "HandoverTipStaysClosed",
            "Top card displays pet photo, name, and clickable member name; welcome message and Safe handover tip show, and dismissed tip stays closed after reload.",
            tipVisibleShot);

        // CHT-04: Three quick replies fill box, counter tracks up to 1000 characters.
        var quickReplies = a1Chat.GetQuickReplyTexts();
        Assert.Equal(3, quickReplies.Count);
        for (var i = 0; i < quickReplies.Count; i++)
        {
            a1Chat.ClickQuickReply(i);
            Assert.Equal(quickReplies[i], a1Chat.GetBodyValue());
            Assert.Equal(quickReplies[i].Length.ToString(), a1Chat.GetCharacterCountText());
        }

        var overLimitText = new string('x', 1005);
        fixture.Adopter1Session.Type(By.Id("body"), overLimitText);
        Assert.Equal(1000, a1Chat.GetBodyValue().Length);
        Assert.Equal("1000", a1Chat.GetCharacterCountText());
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 10, "CHT-04", "QuickRepliesAnd1000Cap",
            "All 3 quick replies populate the box cleanly and input caps at 1000 characters with counter '1000'.");
        fixture.Adopter1Session.WaitVisible(By.Id("body")).Clear();

        // CHT-05: Enter sends; Shift+Enter adds newline and keeps both lines.
        a1Chat.SendTextWithEnter($"Enter message {fixture.RunId}");
        a1Chat.TypeMultilineWithShiftEnterAndSend($"ShiftLine1 {fixture.RunId}", $"ShiftLine2 {fixture.RunId}");

        var multilineBubble = fixture.Adopter1Session.Driver.FindElements(By.CssSelector("#messages .chat-text"))
            .Last(e => e.Text.Contains($"ShiftLine1 {fixture.RunId}", StringComparison.Ordinal));
        Assert.Contains("<br>", multilineBubble.GetAttribute("innerHTML"), StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"ShiftLine1 {fixture.RunId}", multilineBubble.Text);
        Assert.Contains($"ShiftLine2 {fixture.RunId}", multilineBubble.Text);
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 10, "CHT-05", "EnterAndShiftEnterMultiline",
            "Enter sends immediately; Shift+Enter inserts a newline and sent message preserves both lines.");

        // CHT-06: Plain text <b>bold</b>, https link opens in new tab, http stays plain text.
        const string xssAndLinks = "<b>bold</b> https://example.org and http://example.org";
        a1Chat.SendTextWithButton(xssAndLinks);

        void AssertLinkAndEscaping()
        {
            var bubble = fixture.Adopter1Session.Driver.FindElements(By.CssSelector("#messages .chat-text"))
                .Last(e => e.Text.Contains("<b>bold</b>", StringComparison.Ordinal));
            Assert.Contains("<b>bold</b>", bubble.Text);
            Assert.Empty(bubble.FindElements(By.TagName("b")));
            var anchors = bubble.FindElements(By.TagName("a"));
            var link = Assert.Single(anchors);
            Assert.StartsWith("https://example.org", link.GetAttribute("href"), StringComparison.OrdinalIgnoreCase);
            Assert.Equal("_blank", link.GetAttribute("target"));
        }

        AssertLinkAndEscaping();
        fixture.Adopter1Session.Driver.Navigate().Refresh();
        fixture.Adopter1Session.WaitVisible(By.Id("messages"));
        AssertLinkAndEscaping();
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 10, "CHT-06", "PlainTextAndHttpsOnlyLink",
            "'<b>bold</b>' renders as plain text, https://example.org is linked with target='_blank', and http://example.org stays plain text.");
    }

    [Fact, TestPriority(2)]
    public async Task Step02_Polling_Seen_Emails_Photos_Inbox_Suspension_And_NoJs_CHT07_To_CHT10_CHT12_To_CHT14()
    {
        var a1Chat = new ChatConversationPage(fixture.Adopter1Session);
        var r1Chat = new ChatConversationPage(fixture.Rescuer1Session);
        var r1Nav = new NavBarComponent(fixture.Rescuer1Session);

        // CHT-07 (badge) + CHT-08: Rescuer1 has unread messages when outside chat; read resets & email batches.
        r1Chat.Open(fixture.Conv1Id);
        Assert.Equal(0, await fixture.Helper.GetChatUnreadCountAsync(fixture.Conv1Id, fixture.Rescuer1.Email));

        fixture.Rescuer1Session.GoTo("/Pets");
        var emailsBeforeBatch = await fixture.Helper.HasDevFallbackEmailsInLogAsync()
            ? (await fixture.Helper.ReadLoggedEmailsAsync(fixture.Rescuer1.Email, $"New message about {fixture.Pet1Name}")).Count
            : 0;

        a1Chat.Open(fixture.Conv1Id);
        a1Chat.SendTextWithButton($"BatchSecretOne {fixture.RunId}");
        a1Chat.SendTextWithButton($"BatchSecretTwo {fixture.RunId}");

        fixture.Rescuer1Session.Driver.Navigate().Refresh();
        Assert.Equal("2", r1Nav.GetMessagesUnreadBadgeText());
        Assert.Equal(2, await fixture.Helper.GetChatUnreadCountAsync(fixture.Conv1Id, fixture.Rescuer1.Email));

        string? cht08EmailShot = null;
        if (await fixture.Helper.HasDevFallbackEmailsInLogAsync())
        {
            var emailsAfterBatch = await fixture.Helper.ReadLoggedEmailsAsync(fixture.Rescuer1.Email, $"New message about {fixture.Pet1Name}");
            Assert.Equal(emailsBeforeBatch + 1, emailsAfterBatch.Count);
            Assert.DoesNotContain($"BatchSecretOne {fixture.RunId}", emailsAfterBatch[^1].Body);
            Assert.DoesNotContain($"BatchSecretTwo {fixture.RunId}", emailsAfterBatch[^1].Body);
            cht08EmailShot = RetestRecorder.CaptureTextInNewTab(fixture.Rescuer1Session, 10, "CHT-08", "BatchNotificationEmail",
                "Chat Notification Email (CHT-08)", $"To: {fixture.Rescuer1.Email}\nSubject: {emailsAfterBatch[^1].Subject}\nTotal batch emails sent: 1\n\n{emailsAfterBatch[^1].Body}");
        }

        // Open chat clears unread count; navigating to /Pets sends another message -> 2nd email notification.
        r1Chat.Open(fixture.Conv1Id);
        Assert.Null(r1Nav.GetMessagesUnreadBadgeText());
        Assert.Equal(0, await fixture.Helper.GetChatUnreadCountAsync(fixture.Conv1Id, fixture.Rescuer1.Email));

        fixture.Rescuer1Session.GoTo("/Pets");
        a1Chat.SendTextWithButton($"AfterReadThree {fixture.RunId}");
        Assert.Equal(1, await fixture.Helper.GetChatUnreadCountAsync(fixture.Conv1Id, fixture.Rescuer1.Email));
        if (await fixture.Helper.HasDevFallbackEmailsInLogAsync())
        {
            var emailsAfterThird = await fixture.Helper.ReadLoggedEmailsAsync(fixture.Rescuer1.Email, $"New message about {fixture.Pet1Name}");
            Assert.Equal(emailsBeforeBatch + 2, emailsAfterThird.Count);
            Assert.DoesNotContain($"AfterReadThree {fixture.RunId}", emailsAfterThird[^1].Body);
            RetestRecorder.Record(10, "CHT-08", RetestRecorder.GetExpected("CHT-08"),
                "Sent 2 unread messages -> 1 'New message about [pet]' email without message text; after Rescuer 1 read, 3rd message triggered 1 new email without message text.",
                "PASSED", cht08EmailShot!);
        }
        else
        {
            RetestRecorder.RecordFailed(fixture.Rescuer1Session, 10, "CHT-08", "UnreadEmailMissing",
                "Dev fallback email log not present to verify 'New message about [pet]' emails.");
        }

        // CHT-07 (live 5-second polling without reloading + Seen indicator):
        r1Chat.Open(fixture.Conv1Id);
        a1Chat.SendTextWithButton($"LivePollMsg {fixture.RunId}");

        r1Chat.WaitForMessageText($"LivePollMsg {fixture.RunId}", TimeSpan.FromSeconds(10));
        a1Chat.WaitForSeenVisible(TimeSpan.FromSeconds(10));
        var r1PollShot = RetestRecorder.Capture(fixture.Rescuer1Session, 10, "CHT-07", "ReceiverLivePollMessage");
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 10, "CHT-07", "SenderSeenIndicator",
            "Message appeared in receiver's browser via polling without reload and 'Seen' appeared beneath sender's message.",
            r1PollShot);

        // CHT-09: Choose photo -> preview -> remove -> choose again & send -> photo appears; fake.jpg and big6.jpg check.
        a1Chat.ChoosePhoto(fixture.Files.PetJpg);
        Assert.True(a1Chat.IsPhotoPreviewVisible());
        a1Chat.ClearPhotoPreview();
        Assert.False(a1Chat.IsPhotoPreviewVisible());

        a1Chat.ChoosePhoto(fixture.Files.PetJpg);
        Assert.True(a1Chat.IsPhotoPreviewVisible());
        a1Chat.SendSelectedPhoto();
        fixture.Adopter1Session.WaitUntil(
            _ => a1Chat.GetChatPhotoUrls().Count >= 1 && a1Chat.AllChatPhotosLoaded(),
            "Expected uploaded chat photo to appear and load in the conversation.");
        fixture.UploadedChatPhotoUrl = a1Chat.GetChatPhotoUrls().Last();
        var photoSentShot = RetestRecorder.Capture(fixture.Adopter1Session, 10, "CHT-09", "PhotoSentInChat");

        a1Chat.ChoosePhoto(fixture.Files.FakeJpg);
        a1Chat.SendSelectedPhoto();
        a1Chat.WaitForSendError("The photo must be a valid JPEG, PNG or WebP image of up to 40 megapixels.");
        var fakeErrShot = RetestRecorder.Capture(fixture.Adopter1Session, 10, "CHT-09", "FakeJpgRefused");
        a1Chat.ClearPhotoPreview();

        a1Chat.ChoosePhoto(fixture.Files.Big6Jpg);
        a1Chat.SendSelectedPhoto();
        var big6Err = a1Chat.WaitForSendError();
        Assert.False(string.IsNullOrWhiteSpace(big6Err));
        var big6ExactMatch = big6Err.Contains("The photo must be 5 MB or smaller.", StringComparison.Ordinal);
        if (big6ExactMatch)
        {
            RetestRecorder.RecordPassed(fixture.Adopter1Session, 10, "CHT-09", "Big6JpgRefusalMessage",
                $"Photo preview/remove/send succeeded; fake.jpg refused and big6.jpg refused with: '{big6Err}'.",
                photoSentShot, fakeErrShot);
        }
        else
        {
            RetestRecorder.RecordFailed(fixture.Adopter1Session, 10, "CHT-09", "Big6JpgWrongError",
                $"Photo preview/send and fake.jpg matched, but big6.jpg (> 6 MB) returned '{big6Err}' (HTTP 413 request limit from MaxSendBytes = 6 MB) instead of 'The photo must be 5 MB or smaller.'",
                photoSentShot, fakeErrShot);
        }
        a1Chat.ClearPhotoPreview();

        // CHT-10: Open chat photo signed out -> login page; as Adopter 2 -> Page not found.
        fixture.UtilitySession.ClearSession();
        fixture.UtilitySession.GoTo(fixture.UploadedChatPhotoUrl);
        fixture.UtilitySession.WaitUntil(
            d => d.Url.Contains("/login", StringComparison.OrdinalIgnoreCase),
            "Expected signed-out access to chat photo to redirect to login.");
        var photoSignedOutShot = RetestRecorder.Capture(fixture.UtilitySession, 10, "CHT-10", "ChatPhotoSignedOutLogin");

        new LoginPage(fixture.UtilitySession).LoginExpectingSuccess(fixture.Adopter2.Email, fixture.Password);
        fixture.UtilitySession.GoTo(fixture.UploadedChatPhotoUrl);
        Assert.Equal("Page not found", fixture.UtilitySession.WaitVisible(By.CssSelector("h1")).Text.Trim());
        RetestRecorder.RecordPassed(fixture.UtilitySession, 10, "CHT-10", "ChatPhotoOutsiderNotFound",
            "Chat photo address redirected to /login when signed out and returned 'Page not found' for Adopter 2.",
            photoSignedOutShot);

        // CHT-12: Open Messages with 2 conversations (Pet1 read, Pet2 newer & unread "Photo" from Rescuer2).
        new ApplyPage(fixture.Adopter1Session).SubmitApplication(fixture.Pet2Id, "Applying for second chat in inbox check.");
        fixture.UtilitySession.ClearSession();
        new LoginPage(fixture.UtilitySession).LoginExpectingSuccess(fixture.Rescuer2.Email, fixture.Password);
        var r2Reviews = new ApplicationReviewsPage(fixture.UtilitySession);
        r2Reviews.Open(fixture.Pet2Id);
        r2Reviews.ApproveForApplicant(fixture.Adopter1.FullName);
        var r2Chat = r2Reviews.ClickOpenChatForApplicant(fixture.Adopter1.FullName);
        fixture.Conv2Id = r2Chat.GetConversationId();

        r2Chat.ChoosePhoto(fixture.Files.Pet2Jpg);
        r2Chat.SendSelectedPhoto();
        fixture.UtilitySession.WaitUntil(
            _ => r2Chat.GetChatPhotoUrls().Count >= 1 && r2Chat.AllChatPhotosLoaded(),
            "Expected Rescuer2 chat photo message to appear.");

        var inbox = new ChatInboxPage(fixture.Adopter1Session);
        inbox.Open();
        var rows = inbox.GetItems();
        Assert.Equal(2, rows.Count);
        Assert.Contains($"/Messages/{fixture.Conv2Id}", rows[0].Href);
        Assert.Contains($"/Messages/{fixture.Conv1Id}", rows[1].Href);
        Assert.NotNull(rows[0].PhotoSrc);
        Assert.Contains(fixture.Pet2Name, rows[0].Text);
        Assert.Contains(fixture.Rescuer2.FullName, rows[0].Text);
        Assert.Contains("Photo", rows[0].Text);
        Assert.NotNull(rows[0].UnreadBadgeText);
        Assert.StartsWith("1", rows[0].UnreadBadgeText, StringComparison.Ordinal);
        Assert.Null(rows[1].UnreadBadgeText);

        inbox.SelectUnreadFilter();
        var unreadRows = inbox.GetItems();
        var singleUnread = Assert.Single(unreadRows);
        Assert.Contains(fixture.Pet2Name, singleUnread.Text);

        inbox.SelectAllFilter();
        inbox.Search(fixture.Pet1Name);
        var petSearchRows = inbox.GetItems();
        Assert.Contains(fixture.Pet1Name, Assert.Single(petSearchRows).Text);

        inbox.Search(fixture.Rescuer2.FullName);
        var memberSearchRows = inbox.GetItems();
        Assert.Contains(fixture.Rescuer2.FullName, Assert.Single(memberSearchRows).Text);
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 10, "CHT-12", "MessagesInboxOrderFilterSearch",
            "Messages lists newest chats first with pet photo, other member, last message/'Photo', unread count, Unread filter, and search by pet or member name.");

        // CHT-13: Admin suspends Rescuer 1 -> Adopter 1 sees read-only pause banner & no message box; reinstate -> sending works.
        fixture.UtilitySession.ClearSession();
        new LoginPage(fixture.UtilitySession).LoginExpectingSuccess(fixture.Settings.AdminEmail!, fixture.Settings.AdminPassword!);
        var adminUsers = new AdminUsersPage(fixture.UtilitySession);
        adminUsers.SuspendByEmail(fixture.Rescuer1.Email, "Suspended for CHT-13 chat check.");

        a1Chat.Open(fixture.Conv1Id);
        Assert.Contains("Messaging is paused because the other member's account is suspended.", fixture.Adopter1Session.WaitVisible(By.CssSelector("main")).Text);
        Assert.Contains($"LivePollMsg {fixture.RunId}", a1Chat.GetMessagesText());
        Assert.Empty(fixture.Adopter1Session.Driver.FindElements(By.Id("send-form")));
        var suspendedChatShot = RetestRecorder.Capture(fixture.Adopter1Session, 10, "CHT-13", "MessagingPausedSuspended");

        adminUsers.ReinstateByEmail(fixture.Rescuer1.Email, "Reinstated after CHT-13 check.");
        a1Chat.Open(fixture.Conv1Id);
        a1Chat.SendTextWithButton($"ResumedAfterReinstate {fixture.RunId}");
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 10, "CHT-13", "MessagingResumedReinstated",
            "Suspended Rescuer 1 showed 'Messaging is paused because the other member's account is suspended.' with earlier messages and hidden send box; reinstated sending worked.",
            suspendedChatShot);

        // CHT-14: Turn off JavaScript and send a message -> page reloads with the message.
        using (var noJs = new BrowserSession(fixture.Settings, disableJavaScript: true))
        {
            new LoginPage(noJs).LoginExpectingSuccess(fixture.Adopter1.Email, fixture.Password);
            var noJsChat = new ChatConversationPage(noJs);
            noJsChat.Open(fixture.Conv1Id);
            noJsChat.SendWithoutJs($"NoJsMessage {fixture.RunId}");
            Assert.Contains($"NoJsMessage {fixture.RunId}", noJsChat.GetMessagesText());
            RetestRecorder.RecordPassed(noJs, 10, "CHT-14", "NoJsChatMessageReload",
                "With JavaScript disabled, sending a chat message reloaded the page cleanly with the new message displayed.");
        }
    }

    [Fact, TestPriority(3)]
    public async Task Step03_PreUpdateBackfill_And_ChatRateLimit_CHT15_CHT11()
    {
        // Re-sign in Rescuer1 because Step02 suspended and reinstated them (rotating security stamp).
        fixture.Rescuer1Session.ClearSession();
        new LoginPage(fixture.Rescuer1Session).LoginExpectingSuccess(fixture.Rescuer1.Email, fixture.Password);

        // CHT-15: Simulate an adoption approved before AddAdoptionChat and execute the migration backfill SQL.
        new ApplyPage(fixture.Adopter1Session).SubmitApplication(fixture.PetLegacyId, "Pre-update approved adoption for CHT-15.");
        var r1Reviews = new ApplicationReviewsPage(fixture.Rescuer1Session);
        r1Reviews.Open(fixture.PetLegacyId);
        r1Reviews.ApproveForApplicant(fixture.Adopter1.FullName);

        var backfilledConvId = await fixture.Helper.SimulatePreChatApprovedAdoptionAndRunBackfillAsync(fixture.PetLegacyId);
        var a1Apps = new AdopterApplicationsPage(fixture.Adopter1Session);
        var backfilledChat = a1Apps.ClickOpenChatForPet(fixture.PetLegacyName);
        Assert.Equal(backfilledConvId, backfilledChat.GetConversationId());
        Assert.Equal(1, backfilledChat.GetMessageCount());
        Assert.Contains(WelcomeText, backfilledChat.GetMessagesText());
        RetestRecorder.Record(10, "CHT-15", RetestRecorder.GetExpected("CHT-15"),
            "Verified AddAdoptionChat migration backfill SQL created the conversation with only the welcome message via simulated SQL backfill (no real pre-update database was present).",
            "PASSED", RetestRecorder.Capture(fixture.Adopter1Session, 10, "CHT-15", "BackfilledChatWelcomeOnly"));

        // CHT-11: Send more than 30 messages within a minute -> rate limit message; after 1 minute, sending works again.
        fixture.UtilitySession.ClearSession();
        new LoginPage(fixture.UtilitySession).LoginExpectingSuccess(fixture.Rescuer2.Email, fixture.Password);
        var r2Chat = new ChatConversationPage(fixture.UtilitySession);
        r2Chat.Open(fixture.Conv2Id);

        var hitLimitAt = -1;
        fixture.UtilitySession.SuppressSlowMode = true;
        try
        {
            for (var i = 1; i <= 32; i++)
            {
                var body = fixture.UtilitySession.WaitVisible(By.Id("body"));
                body.Clear();
                body.SendKeys($"Burst-{i}");
                fixture.UtilitySession.Click(By.CssSelector("#send-form button[type='submit']"));

                fixture.UtilitySession.WaitUntil(d =>
                {
                    var err = d.FindElements(By.Id("send-error")).FirstOrDefault()?.Text.Trim() ?? string.Empty;
                    if (!string.IsNullOrEmpty(err))
                    {
                        return true;
                    }

                    var msgs = d.FindElements(By.Id("messages")).FirstOrDefault()?.Text ?? string.Empty;
                    var bodyEmpty = string.IsNullOrEmpty(d.FindElements(By.Id("body")).FirstOrDefault()?.GetAttribute("value"));
                    var countReset = d.FindElements(By.Id("count")).FirstOrDefault()?.Text.Trim() == "0";
                    return msgs.Contains($"Burst-{i}", StringComparison.Ordinal) && bodyEmpty && countReset;
                });

                var errorText = r2Chat.GetSendError();
                if (errorText.Contains("You're sending messages too quickly. Wait a moment.", StringComparison.Ordinal))
                {
                    hitLimitAt = i;
                    break;
                }
            }
        }
        finally
        {
            fixture.UtilitySession.SuppressSlowMode = false;
        }

        Assert.InRange(hitLimitAt, 30, 32);
        var rateLimitShot = RetestRecorder.Capture(fixture.UtilitySession, 10, "CHT-11", "ChatRateLimitTriggered");

        await Task.Delay(TimeSpan.FromSeconds(61));
        r2Chat.SendTextWithButton($"PostCooldownMsg {fixture.RunId}");
        RetestRecorder.RecordPassed(fixture.UtilitySession, 10, "CHT-11", "ChatRateLimitRecovered",
            $"Hit rate limit on burst message #{hitLimitAt} ('You're sending messages too quickly. Wait a moment.'); sending succeeded again after 61 seconds.",
            rateLimitShot);

        // Phase 4: Post-adoption updates (private photo upload, XSS escaping, participant-only access).
        var a1UpdateSession = fixture.Adopter1Session;
        a1UpdateSession.GoTo($"/Messages/{fixture.Conv1Id}#updates");
        a1UpdateSession.WaitVisible(By.Id("update-form"));
        a1UpdateSession.WaitExists(By.Id("update-photo")).SendKeys(fixture.Files.FakeJpg);
        a1UpdateSession.Type(By.Id("update-note"), "Bad upload check");
        a1UpdateSession.ClickAndWaitForReload(By.XPath("//form[@id='update-form']//button[@type='submit']"));
        Assert.Contains("The photo must be a valid JPEG, PNG or WebP image", a1UpdateSession.GetStatusMessage());

        new OpenQA.Selenium.Support.UI.SelectElement(a1UpdateSession.WaitVisible(By.Id("update-milestone"))).SelectByText("First week home");
        a1UpdateSession.WaitExists(By.Id("update-photo")).SendKeys(fixture.Files.PetJpg);
        a1UpdateSession.Type(By.Id("update-note"), "Settling in nicely! <b>bold</b>");
        a1UpdateSession.ClickAndWaitForReload(By.XPath("//form[@id='update-form']//button[@type='submit']"));
        Assert.Equal("Post-adoption update shared.", a1UpdateSession.GetStatusMessage());

        var updatesText = a1UpdateSession.WaitVisible(By.Id("updates")).Text;
        Assert.Contains("First week home", updatesText);
        Assert.Contains("Settling in nicely! <b>bold</b>", updatesText);
        var updateImgSrc = a1UpdateSession.WaitVisible(By.CssSelector("#updates img")).GetAttribute("src")!;
        Assert.Contains("/Messages/Photo/", updateImgSrc);

        // Non-participant cannot open the private update photo.
        var updatePhotoPath = new Uri(updateImgSrc).PathAndQuery;
        fixture.UtilitySession.GoTo(updatePhotoPath);
        Assert.Contains("Error 404", fixture.UtilitySession.WaitVisible(By.CssSelector("main")).Text);

        // Rescuer 1 sees the shared update and photo.
        fixture.Rescuer1Session.GoTo($"/Messages/{fixture.Conv1Id}#updates");
        Assert.Contains("Settling in nicely! <b>bold</b>", fixture.Rescuer1Session.WaitVisible(By.Id("updates")).Text);
        Assert.NotEmpty(fixture.Rescuer1Session.Driver.FindElements(By.CssSelector("#updates img")));
    }
}
