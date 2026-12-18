using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace StrayPetsAdoption.Tests;

/// <summary>
/// The FurEver paw is the browser icon on every page: the files are served locally from wwwroot and the one shared
/// layout links them in its head.
/// </summary>
public class SiteIconTests
{
    private static readonly string WebRoot = Path.Combine(RepoRoot(), "src", "StrayPetsAdoption.Web");

    [Fact]
    public void The_icon_files_are_in_wwwroot()
    {
        foreach (var name in new[] { "favicon.ico", "favicon.svg", "apple-touch-icon.png" })
        {
            Assert.True(File.Exists(Path.Combine(WebRoot, "wwwroot", name)), $"wwwroot/{name} is missing.");
        }
    }

    [Fact]
    public void The_ico_holds_16_32_and_48_pixel_images_and_is_not_the_template_icon()
    {
        var bytes = File.ReadAllBytes(Path.Combine(WebRoot, "wwwroot", "favicon.ico"));

        // ICONDIR: reserved 0, type 1 (icon), then the image count; each 16-byte entry starts with width and height.
        Assert.Equal((0, 1), (BitConverter.ToUInt16(bytes, 0), BitConverter.ToUInt16(bytes, 2)));
        int count = BitConverter.ToUInt16(bytes, 4);
        var sizes = Enumerable.Range(0, count).Select(i => (int)bytes[6 + (i * 16)]).Order().ToArray();
        Assert.Equal([16, 32, 48], sizes);
        Assert.NotEqual(5430, bytes.Length); // the ASP.NET project template's favicon
    }

    [Fact]
    public void The_svg_icon_is_the_brand_paw_in_the_site_colours()
    {
        var svg = File.ReadAllText(Path.Combine(WebRoot, "wwwroot", "favicon.svg"));

        Assert.StartsWith("<svg xmlns=\"http://www.w3.org/2000/svg\"", svg);
        Assert.Contains("#f6e6a5", svg); // --butter
        Assert.Contains("#2f62a5", svg); // --blue-deep
        Assert.DoesNotContain("http://", svg.Replace("http://www.w3.org/2000/svg", string.Empty)); // nothing fetched from the network
    }

    [Fact]
    public void The_apple_touch_icon_is_a_180_pixel_png()
    {
        var bytes = File.ReadAllBytes(Path.Combine(WebRoot, "wwwroot", "apple-touch-icon.png"));

        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], bytes[..4]);
        int Big(int at) => (bytes[at] << 24) | (bytes[at + 1] << 16) | (bytes[at + 2] << 8) | bytes[at + 3];
        Assert.Equal((180, 180), (Big(16), Big(20))); // IHDR width and height
    }

    [Fact]
    public void The_shared_layout_links_every_icon_in_its_head()
    {
        var layout = File.ReadAllText(Path.Combine(WebRoot, "Views", "Shared", "_Layout.cshtml"));
        var head = layout[..layout.IndexOf("</head>", StringComparison.Ordinal)];

        Assert.Matches(new Regex("<link rel=\"icon\" href=\"~/favicon\\.ico\""), head);
        Assert.Matches(new Regex("<link rel=\"icon\" href=\"~/favicon\\.svg\" type=\"image/svg\\+xml\""), head);
        Assert.Matches(new Regex("<link rel=\"apple-touch-icon\" href=\"~/apple-touch-icon\\.png\""), head);
    }

    [Fact]
    public void Every_page_uses_the_shared_layout()
    {
        // Only _Layout has a <head>; site and admin pages both start from it, so they all get the icon.
        var views = Directory.GetFiles(WebRoot, "*.cshtml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));
        Assert.Equal(["_Layout.cshtml"], views.Where(f => File.ReadAllText(f).Contains("<head>")).Select(Path.GetFileName));

        foreach (var viewStart in new[] { Path.Combine(WebRoot, "Views", "_ViewStart.cshtml"), Path.Combine(WebRoot, "Areas", "Admin", "Views", "_ViewStart.cshtml") })
        {
            Assert.Contains("Layout = \"_Layout\"", File.ReadAllText(viewStart));
        }
    }

    /// <summary>The repository folder, found from this file's own path so it works wherever the tests are built.</summary>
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
