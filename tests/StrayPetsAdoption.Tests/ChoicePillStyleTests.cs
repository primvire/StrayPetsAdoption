using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace StrayPetsAdoption.Tests;

/// <summary>
/// The Species and Age information pills stay flat and in the site palette: selection shows by colour and border
/// (and aria-pressed or the radio's checked state), never by a checkmark, shadow or lift.
/// </summary>
public class ChoicePillStyleTests
{
    private static readonly string WebRoot = Path.Combine(RepoRoot(), "src", "StrayPetsAdoption.Web");

    private static string PillCss()
    {
        var css = File.ReadAllText(Path.Combine(WebRoot, "wwwroot", "css", "theme.css"));
        var start = css.IndexOf("/* Choice pills on the listing form", StringComparison.Ordinal);
        Assert.True(start >= 0, "The choice pill styles are missing from theme.css.");
        var end = css.IndexOf(".pet-age-line", start, StringComparison.Ordinal);
        return css[start..end];
    }

    [Fact]
    public void The_pills_have_no_checkmark()
    {
        var form = File.ReadAllText(Path.Combine(WebRoot, "Views", "Shared", "_PetFormBasics.cshtml"));

        Assert.DoesNotContain("&#10003;", form);
        Assert.DoesNotContain("✓", form);
        Assert.DoesNotContain("choice-pill-check", form);
        Assert.DoesNotContain("choice-pill-check", PillCss());
        Assert.DoesNotMatch(new Regex(@"(^|[\s;{])content\s*:"), PillCss()); // no ::before/::after tick either
    }

    [Fact]
    public void The_pills_are_flat()
    {
        var css = PillCss();

        Assert.DoesNotContain("box-shadow", css);
        Assert.DoesNotContain("text-shadow", css);
        Assert.DoesNotContain("filter:", css);
        Assert.DoesNotContain("transform", css);
        Assert.DoesNotContain("--offset", css);
        Assert.DoesNotContain("--lift-shadow", css);
    }

    [Fact]
    public void The_pills_use_the_site_palette_for_both_states()
    {
        var css = PillCss();

        // Every colour comes from the theme variables (white text on blue is the only literal), as for the trait pills.
        var literals = Regex.Matches(css, "#[0-9a-fA-F]{3,8}\\b").Select(m => m.Value.ToLowerInvariant()).Distinct();
        Assert.Equal(["#fff"], literals);

        var off = Regex.Match(css, @"\.choice-pill \{(?<body>[^}]*)\}").Groups["body"].Value;
        Assert.Contains("background: var(--paper)", off);
        Assert.Contains("border: 1.5px solid var(--sky)", off);
        Assert.Contains("color: var(--ink)", off);

        var on = Regex.Match(css, @"\.btn-check:checked \+ \.choice-pill \{(?<body>[^}]*)\}").Groups["body"].Value;
        Assert.Contains("background: var(--blue)", on);
        Assert.Contains("border-color: var(--blue)", on);
        Assert.Contains("color: #fff", on);
        Assert.Contains(".choice-pill.is-selected,", css); // species buttons share the selected look
    }

    [Fact]
    public void Selection_never_changes_the_pill_size()
    {
        var css = PillCss();

        // One weight for both states, so choosing a pill never nudges its neighbours.
        Assert.Single(Regex.Matches(css, "font-weight"));
        Assert.DoesNotContain("padding", Regex.Match(css, @"\.btn-check:checked \+ \.choice-pill \{[^}]*\}").Value);
    }

    [Fact]
    public void Keyboard_focus_shows_a_plain_outline()
    {
        Assert.Matches(new Regex(@"\.btn-check:focus-visible \+ \.choice-pill \{ outline: 2px solid var\(--blue-ink\); outline-offset: 2px; \}"), PillCss());
    }

    [Fact]
    public void The_species_toggle_is_a_labelled_radio_group_styled_as_choice_pills()
    {
        var form = File.ReadAllText(Path.Combine(WebRoot, "Views", "Shared", "_PetFormBasics.cshtml"));

        // Real radios: checked state, arrow keys and form posting come from the browser, with or without JavaScript.
        Assert.Contains("role=\"radiogroup\" aria-labelledby=\"species-label\" data-species-picker", form);
        Assert.Contains("class=\"btn-check species-radio\"", form);
        Assert.Contains("name=\"Species\"", form);
        Assert.Contains("id=\"@inputId\"", form); // Species_Dog, Species_Cat
        Assert.Contains("<label class=\"species-option choice-pill\" for=\"@inputId\">@species</label>", form);
        Assert.Contains("PetSpecies[] speciesChoices", form);
        Assert.DoesNotContain("species-check", form);
        Assert.DoesNotContain("<svg", form);
        Assert.Contains("type=\"radio\" class=\"btn-check\" name=\"AgeInformation\"", form);
    }

    [Fact]
    public void The_species_toggle_styles_only_lay_the_pills_out()
    {
        var css = File.ReadAllText(Path.Combine(WebRoot, "wwwroot", "css", "theme.css"));
        var start = css.IndexOf("/* Species toggle (Dog / Cat)", StringComparison.Ordinal);
        Assert.True(start >= 0, "The species toggle layout is missing from theme.css.");
        var block = css[start..css.IndexOf("border-color: var(--red); }", start, StringComparison.Ordinal)];

        // The look comes from .choice-pill; nothing here adds colour, a tick, a shadow or movement.
        Assert.DoesNotContain("background", block);
        Assert.DoesNotContain("box-shadow", block);
        Assert.DoesNotContain("transform", block);
        Assert.DoesNotContain("species-check", css);
        Assert.DoesNotMatch(new Regex("#[0-9a-fA-F]{3,8}\\b"), block);
    }

    private static string RepoRoot([CallerFilePath] string thisFile = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(thisFile)!);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "StrayPetsAdoption.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("StrayPetsAdoption.slnx was not found above the test sources.");
    }
}
