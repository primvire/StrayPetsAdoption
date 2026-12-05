using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Accounts;
using StrayPetsAdoption.Web.ViewModels.Account;

namespace StrayPetsAdoption.Tests;

/// <summary>Registration takes the name in parts: given name, surname and an optional suffix.</summary>
public class PersonNameTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Theory]
    [InlineData("Juan", "Dela Cruz", "Jr.", "Juan Dela Cruz Jr.")]
    [InlineData("Maria Clara", "Santos", null, "Maria Clara Santos")]
    [InlineData("  Jose   Protasio ", " Rizal ", "", "Jose Protasio Rizal")]
    [InlineData("Ferdinand", "Marcos", "II", "Ferdinand Marcos II")]
    public void Parts_join_into_the_full_name(string given, string surname, string? suffix, string expected)
    {
        Assert.Equal(expected, PersonName.Compose(given, surname, suffix));
    }

    [Theory]
    [InlineData("jr", "Jr.")]
    [InlineData("SR.", "Sr.")]
    [InlineData("iii", "III")]
    [InlineData(" IV ", "IV")]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("Esq.", null)]
    public void Suffixes_take_their_listed_spelling(string? typed, string? expected)
    {
        Assert.Equal(expected, PersonName.NormalizeSuffix(typed));
    }

    [Theory]
    [InlineData("Jr.", true)]
    [InlineData("", true)]
    [InlineData("PhD", false)]
    public void The_form_accepts_only_listed_suffixes(string suffix, bool valid)
    {
        var model = new RegisterViewModel
        {
            GivenName = "Juan", Surname = "Dela Cruz", Suffix = suffix,
            Email = "form@test.example", Password = AccountTestHost.Password, ConfirmPassword = AccountTestHost.Password,
            Role = UserRole.Adopter, ValidId = new FakeFile(), AcceptTerms = true,
        };

        var results = new List<ValidationResult>();
        Assert.Equal(valid, Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true));
    }

    [Theory]
    [InlineData("", "Dela Cruz")]
    [InlineData("Juan", " ")]
    public void Name_and_surname_are_required(string given, string surname)
    {
        var model = new RegisterViewModel
        {
            GivenName = given, Surname = surname,
            Email = "form@test.example", Password = AccountTestHost.Password, ConfirmPassword = AccountTestHost.Password,
            Role = UserRole.Adopter, ValidId = new FakeFile(), AcceptTerms = true,
        };

        Assert.False(Validator.TryValidateObject(model, new ValidationContext(model), [], validateAllProperties: true));
    }

    [Fact]
    public async Task Registration_stores_the_parts_and_the_full_name()
    {
        using var host = new AccountTestHost(_database);
        var request = AccountTestHost.Registration("parts@test.example") with { GivenName = " Juan ", Surname = "Dela Cruz", Suffix = "jr" };

        Assert.True((await host.Accounts().RegisterAsync(request)).Succeeded);

        await using var db = _database.CreateContext();
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Email == "parts@test.example");
        Assert.Equal(("Juan", "Dela Cruz", "Jr."), (user.GivenName, user.Surname, user.Suffix));
        Assert.Equal("Juan Dela Cruz Jr.", user.FullName);
    }

    public void Dispose() => _database.Dispose();
}
