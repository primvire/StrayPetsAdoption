using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Identity;

namespace StrayPetsAdoption.Tests;

/// <summary>The navbar shows the member's first name, taken from their full name.</summary>
public class NavbarNameTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Theory]
    [InlineData("Juan Dela Cruz", "Juan")]
    [InlineData("  Maria   Clara ", "Maria")]
    [InlineData("Cher", "Cher")]
    [InlineData("José Rizal", "José")]
    [InlineData("<b>Ana</b> Cruz", "<b>Ana</b>")]
    [InlineData("", "My profile")]
    [InlineData("   ", "My profile")]
    [InlineData(null, "My profile")]
    [InlineData("Abcdefghijklmnopqrstuvwxyz Smith", "Abcdefghijklmnopqrstuvw…")]
    public void First_name_is_the_first_word_of_the_full_name(string? fullName, string expected)
    {
        // Razor encodes the claim when the navbar shows it, so markup in a name stays text.
        Assert.Equal(expected, AppClaimTypes.FirstNameOf(fullName));
    }

    [Fact]
    public async Task Sign_in_claims_carry_the_first_name()
    {
        using var host = new AccountTestHost(_database);
        var user = await host.CreateUserAsync("juan@test.example", fullName: "Juan Dela Cruz");

        var principal = await host.PrincipalForAsync(user.Id);

        Assert.Equal("Juan", principal.FindFirst(AppClaimTypes.FirstName)?.Value);
        Assert.Equal("juan@test.example", principal.Identity?.Name);
    }

    public void Dispose() => _database.Dispose();
}
