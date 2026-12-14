using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;

namespace StrayPetsAdoption.E2E.Tests.PageObjects;

public sealed class RegisterPage(BrowserSession session)
{
    public void Open()
    {
        session.GoTo("/Account/Register");
        session.WaitVisible(By.Id("GivenName"));
    }

    public void Register(
        string givenName,
        string surname,
        string? suffix,
        string email,
        string password,
        string role,
        string validIdPath,
        string? shelterName = null,
        string? shelterCertPath = null)
    {
        Open();
        session.Type(By.Id("GivenName"), givenName);
        session.Type(By.Id("Surname"), surname);
        if (!string.IsNullOrEmpty(suffix))
        {
            session.SelectByValue(By.Id("Suffix"), suffix);
        }

        session.Type(By.Id("Email"), email);
        session.Type(By.Id("Password"), password);
        session.Type(By.Id("ConfirmPassword"), password);
        session.SelectByValue(By.Id("Role"), role);
        session.UploadFile(By.Id("ValidId"), validIdPath);

        if (role == "Shelter")
        {
            session.WaitVisible(By.Id("ShelterName"));
            if (!string.IsNullOrEmpty(shelterName))
            {
                session.Type(By.Id("ShelterName"), shelterName);
            }

            if (!string.IsNullOrEmpty(shelterCertPath))
            {
                session.UploadFile(By.Id("ShelterCertificate"), shelterCertPath);
            }
        }

        var terms = session.WaitVisible(By.Id("AcceptTerms"));
        if (!terms.Selected)
        {
            session.Click(By.Id("AcceptTerms"));
        }

        session.Click(By.CssSelector("form button[type='submit']"));
        session.WaitUntil(d => d.Url.Contains("/Account/VerifyEmail", StringComparison.OrdinalIgnoreCase),
            $"Expected redirect to VerifyEmail after registering {email}");
    }
}

public sealed class VerifyEmailPage(BrowserSession session)
{
    public void Verify(string email, string code)
    {
        if (!session.Driver.Url.Contains("/Account/VerifyEmail", StringComparison.OrdinalIgnoreCase))
        {
            session.GoTo("/Account/VerifyEmail");
        }

        session.Type(By.Id("Email"), email);
        session.Type(By.Id("Code"), code);
        session.Click(By.CssSelector("button.btn-butter[type='submit']"));
        session.WaitUntil(d => d.Url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
            $"Expected redirect to Login after verifying email {email}");
    }
}

public sealed class LoginPage(BrowserSession session)
{
    public void Open()
    {
        session.GoTo("/Account/Login");
        session.WaitVisible(By.Id("Email"));
    }

    public void Login(string email, string password)
    {
        session.GoTo("/Account/Login");
        session.Type(By.Id("Email"), email);
        session.Type(By.Id("Password"), password);
        session.Click(By.CssSelector("form button[type='submit']"));
        session.WaitUntil(
            d => !d.Url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase)
                || d.FindElements(By.CssSelector(".validation-summary-errors li, [role='alert']")).Any(e => e.Displayed && !string.IsNullOrWhiteSpace(e.Text)),
            $"Login did not complete for {email}");
    }

    public void LoginExpectingSuccess(string email, string password)
    {
        session.GoTo("/Account/Login");
        session.Type(By.Id("Email"), email);
        session.Type(By.Id("Password"), password);
        session.ClickAndWaitForReload(By.CssSelector("form button[type='submit']"));
        session.WaitUntil(
            d => !d.Url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
            $"Expected successful login redirect for {email}");
    }

    public string LoginExpectingError(string email, string password)
    {
        if (!session.Driver.Url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase))
        {
            session.GoTo("/Account/Login");
        }

        session.Type(By.Id("Email"), email);
        session.Type(By.Id("Password"), password);
        session.ClickAndWaitForReload(By.CssSelector("form button[type='submit']"));
        var alert = session.WaitVisible(By.CssSelector(".validation-summary-errors li, [role='alert']"));
        return alert.Text.Trim();
    }

    public ForgotPasswordPage ClickForgotPassword()
    {
        session.GoTo("/Account/Login");
        session.Click(By.CssSelector("a[href*='/Password/Forgot']"));
        session.WaitVisible(By.Id("Email"));
        return new ForgotPasswordPage(session);
    }
}

public sealed class ForgotPasswordPage(BrowserSession session)
{
    public void Open()
    {
        session.GoTo("/Password/Forgot");
        session.WaitVisible(By.Id("Email"));
    }

    public VerifyResetCodePage RequestCode(string email)
    {
        if (!session.Driver.Url.Contains("/Password/Forgot", StringComparison.OrdinalIgnoreCase))
        {
            Open();
        }

        session.Type(By.Id("Email"), email);
        session.ClickAndWaitForReload(By.CssSelector("button.btn-butter[type='submit']"));
        session.WaitUntil(
            d => d.Url.Contains("/Password/VerifyCode", StringComparison.OrdinalIgnoreCase),
            $"Expected redirect to VerifyCode after forgot-password request for {email}");
        return new VerifyResetCodePage(session);
    }
}

public sealed class VerifyResetCodePage(BrowserSession session)
{
    public void Open()
    {
        session.GoTo("/Password/VerifyCode");
        session.WaitVisible(By.Id("Code"));
    }

    public ResetPasswordPage SubmitCodeExpectingSuccess(string email, string code)
    {
        if (!session.Driver.Url.Contains("/Password/VerifyCode", StringComparison.OrdinalIgnoreCase))
        {
            Open();
        }

        session.Type(By.Id("Email"), email);
        session.Type(By.Id("Code"), code);
        session.ClickAndWaitForReload(By.CssSelector("button.btn-butter[type='submit']"));
        session.WaitUntil(
            d => d.Url.Contains("/Password/Reset", StringComparison.OrdinalIgnoreCase),
            $"Expected redirect to /Password/Reset after valid code for {email}");
        return new ResetPasswordPage(session);
    }

    public string SubmitCodeExpectingError(string email, string code)
    {
        if (!session.Driver.Url.Contains("/Password/VerifyCode", StringComparison.OrdinalIgnoreCase))
        {
            Open();
        }

        session.Type(By.Id("Email"), email);
        session.Type(By.Id("Code"), code);
        session.ClickAndWaitForReload(By.CssSelector("button.btn-butter[type='submit']"));
        session.WaitUntil(
            d => d.FindElements(By.CssSelector(".validation-summary-errors li, span.field-validation-error, [role='alert']"))
                .Any(e => e.Displayed && !string.IsNullOrWhiteSpace(e.Text)),
            $"Expected validation error after submitting invalid reset code for {email}");

        return string.Join(" | ", session.Driver
            .FindElements(By.CssSelector(".validation-summary-errors li, span.field-validation-error, [role='alert']"))
            .Where(e => e.Displayed && !string.IsNullOrWhiteSpace(e.Text))
            .Select(e => e.Text.Trim()));
    }

    public void ClickResendCode()
    {
        session.ClickAndWaitForReload(By.XPath("//button[contains(normalize-space(), 'Resend code')]"));
        session.WaitUntil(
            d => d.Url.Contains("/Password/VerifyCode", StringComparison.OrdinalIgnoreCase),
            "Expected redirect back to /Password/VerifyCode after resending reset code");
    }
}

public sealed class ResetPasswordPage(BrowserSession session)
{
    public void SubmitExpectingSuccess(string newPassword, string confirmPassword)
    {
        session.Type(By.Id("NewPassword"), newPassword);
        session.Type(By.Id("ConfirmPassword"), confirmPassword);
        session.ClickAndWaitForReload(By.CssSelector("button.btn-butter[type='submit']"));
        session.WaitUntil(
            d => d.Url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
            "Expected redirect to /Account/Login after password reset succeeded");
    }

    public string SubmitExpectingFailure(string newPassword, string confirmPassword, bool expectServerPost = false)
    {
        session.Type(By.Id("NewPassword"), newPassword);
        session.Type(By.Id("ConfirmPassword"), confirmPassword);
        if (expectServerPost)
        {
            session.ClickAndWaitForReload(By.CssSelector("button.btn-butter[type='submit']"));
        }
        else
        {
            session.Click(By.CssSelector("button.btn-butter[type='submit']"));
        }

        session.WaitUntil(
            d => d.Url.Contains("/Password/Reset", StringComparison.OrdinalIgnoreCase)
                && d.FindElements(By.CssSelector(".validation-summary-errors li, span.field-validation-error, [role='alert']"))
                    .Any(e => e.Displayed && !string.IsNullOrWhiteSpace(e.Text)),
            "Expected validation/password policy error on /Password/Reset");

        return string.Join(" | ", session.Driver
            .FindElements(By.CssSelector(".validation-summary-errors li, span.field-validation-error, [role='alert']"))
            .Where(e => e.Displayed && !string.IsNullOrWhiteSpace(e.Text))
            .Select(e => e.Text.Trim()));
    }
}
