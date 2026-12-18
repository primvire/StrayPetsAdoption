using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Accounts;
using StrayPetsAdoption.Web.ViewModels.Account;

namespace StrayPetsAdoption.Tests;

/// <summary>Registration requires agreeing to the Terms of Service and Privacy Policy, and records the agreement.</summary>
public class RegistrationTermsTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly AccountTestHost _host;

    public RegistrationTermsTests() => _host = new AccountTestHost(_database);

    [Fact]
    public async Task Without_agreement_no_account_is_created_and_no_code_is_sent()
    {
        var result = await _host.Accounts().RegisterAsync(AccountTestHost.Registration("noterms@test.example", acceptedTerms: false));

        Assert.False(result.Succeeded);
        Assert.Equal(AccountService.TermsRequiredMessage, Assert.Single(result.Errors));
        Assert.Empty(_host.SentEmails);
        await using var db = _database.CreateContext();
        Assert.False(await db.Users.AnyAsync(u => u.Email == "noterms@test.example"));
    }

    [Fact]
    public async Task Agreement_time_and_version_are_recorded()
    {
        var result = await _host.Accounts().RegisterAsync(AccountTestHost.Registration("terms@test.example"));

        Assert.True(result.Succeeded);
        await using var db = _database.CreateContext();
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Email == "terms@test.example");
        Assert.Equal(LegalTerms.CurrentVersion, user.TermsVersion);
        Assert.Equal(_database.Clock.GetUtcNow(), user.AcceptedTermsAt);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Registration_form_requires_the_box_to_be_ticked(bool ticked, bool valid)
    {
        var model = new RegisterViewModel
        {
            GivenName = "New",
            Surname = "Adopter",
            Email = "form@test.example",
            PhoneNumber = "09171234567",
            DateOfBirth = new DateOnly(2000, 1, 1),
            Password = AccountTestHost.Password,
            ConfirmPassword = AccountTestHost.Password,
            Role = UserRole.Adopter,
            ValidId = new FakeFile(),
            IdSelfie = new FakeFile(),
            AcceptTerms = ticked,
        };

        var results = new List<ValidationResult>();
        Assert.Equal(valid, Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true));
        Assert.Equal(!valid, results.Any(r => r.MemberNames.Contains(nameof(RegisterViewModel.AcceptTerms))
            && r.ErrorMessage == AccountService.TermsRequiredMessage));
    }

    public void Dispose()
    {
        _host.Dispose();
        _database.Dispose();
    }
}
