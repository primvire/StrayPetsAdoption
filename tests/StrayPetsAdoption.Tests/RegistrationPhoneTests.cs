using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.ViewModels.Account;

namespace StrayPetsAdoption.Tests;

/// <summary>Registration requires a valid 11-digit Philippine mobile number (09XXXXXXXXX).</summary>
public class RegistrationPhoneTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly AccountTestHost _host;

    public RegistrationPhoneTests() => _host = new AccountTestHost(_database);

    [Theory]
    [InlineData("09171234567", true)]
    [InlineData(" 09981234567 ", true)]
    [InlineData("", false)]
    [InlineData("0917123456", false)]      // 10 digits (incomplete)
    [InlineData("091712345678", false)]    // 12 digits (too long)
    [InlineData("08171234567", false)]     // wrong prefix
    [InlineData("63917123456", false)]     // does not start with 09
    [InlineData("+639171234567", false)]   // includes + and 12 digits
    [InlineData("0917-123-4567", false)]   // contains dashes
    [InlineData("0917123456a", false)]     // contains letter
    public void Philippine_mobile_validator_enforces_exact_11_digits_starting_with_09(string input, bool expected)
    {
        Assert.Equal(expected, PhilippineMobileNumber.IsValid(input));
    }

    [Theory]
    [InlineData("09171234567", true, null)]
    [InlineData("", false, PhilippineMobileNumber.RequiredMessage)]
    [InlineData("0917123456", false, PhilippineMobileNumber.InvalidMessage)]
    [InlineData("091712345678", false, PhilippineMobileNumber.InvalidMessage)]
    [InlineData("08171234567", false, PhilippineMobileNumber.InvalidMessage)]
    [InlineData("0917123456a", false, PhilippineMobileNumber.InvalidMessage)]
    public void Registration_form_validates_telephone_number(string phoneNumber, bool valid, string? expectedError)
    {
        var model = new RegisterViewModel
        {
            GivenName = "Juan",
            Surname = "Dela Cruz",
            Email = "phone@test.example",
            PhoneNumber = phoneNumber,
            DateOfBirth = new DateOnly(2000, 1, 1),
            Password = AccountTestHost.Password,
            ConfirmPassword = AccountTestHost.Password,
            Role = UserRole.Adopter,
            ValidId = new FakeFile(),
            IdSelfie = new FakeFile(),
            AcceptTerms = true,
        };

        var results = new List<ValidationResult>();
        Assert.Equal(valid, Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true));

        if (expectedError is not null)
        {
            Assert.Contains(results, r => r.MemberNames.Contains(nameof(RegisterViewModel.PhoneNumber))
                && r.ErrorMessage == expectedError);
        }
    }

    [Fact]
    public async Task Valid_telephone_number_is_saved_on_the_account()
    {
        var result = await _host.Accounts().RegisterAsync(
            AccountTestHost.Registration("validphone@test.example", phoneNumber: " 09171234567 "));

        Assert.True(result.Succeeded);
        await using var db = _database.CreateContext();
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Email == "validphone@test.example");
        Assert.Equal("09171234567", user.PhoneNumber);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0917123456")]
    [InlineData("091712345678")]
    [InlineData("08171234567")]
    public async Task Invalid_telephone_number_creates_no_account_and_sends_no_email(string phoneNumber)
    {
        var result = await _host.Accounts().RegisterAsync(
            AccountTestHost.Registration("badphone@test.example", phoneNumber: phoneNumber));

        Assert.False(result.Succeeded);
        Assert.Equal(PhilippineMobileNumber.InvalidMessage, Assert.Single(result.Errors));
        Assert.Empty(_host.SentEmails);
        await using var db = _database.CreateContext();
        Assert.False(await db.Users.AnyAsync(u => u.Email == "badphone@test.example"));
    }

    public void Dispose()
    {
        _host.Dispose();
        _database.Dispose();
    }
}
