using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;

namespace StrayPetsAdoption.E2E.Tests.PageObjects;

public sealed class AccountVerificationPage(BrowserSession session)
{
    public void Open()
    {
        session.GoTo("/Profile");
        session.WaitVisible(By.XPath("//h1[normalize-space()='Account and verification']"));
    }

    public string GetMainText() => session.WaitVisible(By.CssSelector("main")).Text;

    public string GetDisplayHeadingText() => session.WaitVisible(By.CssSelector("main p.lead")).Text.Trim();

    public string? GetAccountProfileId()
    {
        var links = session.Driver.FindElements(By.CssSelector("a[href*='/Profile/Details/']"));
        var href = links.FirstOrDefault()?.GetAttribute("href");
        return href?.Split('/').LastOrDefault();
    }

    public bool HasValidIdUploadForm() =>
        session.Driver.FindElements(By.Id("ValidId")).Any(e => e.Displayed)
        && session.Driver.FindElements(By.Id("IdSelfie")).Any(e => e.Displayed);

    public bool HasShelterUploadForm() =>
        session.Driver.FindElements(By.Id("ShelterCertificate")).Any(e => e.Displayed);

    /// <summary>Resubmits the ID with a photo of the member holding it; the form requires both.</summary>
    public void UploadValidId(string filePath, string idSelfiePath)
    {
        session.UploadFile(By.Id("ValidId"), filePath);
        session.UploadFile(By.Id("IdSelfie"), idSelfiePath);
        session.ClickAndWaitForReload(By.CssSelector("form[action*='submit-id'] button[type='submit']"));
        session.WaitVisible(By.XPath("//h1[normalize-space()='Account and verification']"));
    }

    public void SubmitShelterUpgrade(string shelterName, string certificatePath)
    {
        session.Type(By.Id("ShelterName"), shelterName);
        session.UploadFile(By.Id("ShelterCertificate"), certificatePath);
        session.ClickAndWaitForReload(By.CssSelector("form[action*='submit-shelter'] button[type='submit']"));
        session.WaitVisible(By.XPath("//h1[normalize-space()='Account and verification']"));
    }
}
