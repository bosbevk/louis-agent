using System.Security.Cryptography;

namespace LouisAgent.Web.Tests.Rules.Sites;

/// <summary>
/// A site's layout files come from our own address: Bootstrap, highlight.js and the fonts are carried in the
/// framework's web, unchanged, each with its licence. So a page keeps its look with no other server reachable.
/// </summary>
public class SitesCarryTheirLayoutTests
{
    /// <summary>The address the framework's web is served under.</summary>
    private const string OurAddress = "_content/LouisAgent.Web/";

    /// <summary>The line of a site's <c>app.scss</c> that takes the carried fonts.</summary>
    private const string FontSheetLine = "@forward \"web/settings/fonts\";";

    /// <summary>The folder those addresses are served from.</summary>
    private static readonly string Served = Path.Combine(TestPaths.RepoRoot, "src/web/LouisAgent.Web/wwwroot");

    /// <summary>The Sass of the framework's web and of the themes.</summary>
    private static readonly string[] FrameworkStyles =
    [
        Path.Combine(TestPaths.RepoRoot, "src/web/LouisAgent.Web"),
        Path.Combine(TestPaths.RepoRoot, "src/web/LouisAgent.Web.Themes")
    ];

    /// <summary>The attributes by which a page links or lists a file, each up to its value.</summary>
    private static readonly string[] Linking = ["href=\"", "src=\""];

    /// <summary>
    /// The one thing a page may still fetch from another server: the code-review app's two terminal fonts.
    /// </summary>
    private static readonly string[] Allowed =
    [
        "LouisAgent.CodeReview: https://fonts.googleapis.com",
        "LouisAgent.CodeReview: https://fonts.gstatic.com",
        "LouisAgent.CodeReview: https://fonts.googleapis.com/css2?family=IBM+Plex+Mono:wght@400;600"
        + "&family=VT323&display=swap"
    ];

    /// <summary>Every font file every site gets from us.</summary>
    private static readonly string[] CarriedFonts =
    [
        "fonts/geist/geist-latin.woff2",
        "fonts/geist/geist-latin-ext.woff2",
        "fonts/geist-mono/geist-mono-latin.woff2",
        "fonts/geist-mono/geist-mono-latin-ext.woff2",
        "fonts/geist-mono/geist-mono-symbols.woff2",
        "fonts/google-sans/google-sans-latin.woff2",
        "fonts/google-sans/google-sans-latin-ext.woff2"
    ];

    /// <summary>A site's page fetches nothing from another server but what is named.</summary>
    [Test]
    public void ASitesPage_FetchesNothingFromElsewhere_ButTheTerminalFonts()
    {
        var addresses = ReadAddresses();
        var elsewhere = addresses
            .Where(named => IsElsewhere(named.Address))
            .Select(named => $"{named.Site}: {named.Address}");

        Assert.Multiple(() =>
        {
            Assert.That(addresses.Select(named => named.Site).Distinct().Count(), Is.GreaterThanOrEqualTo(4),
                "the sites' pages were read");
            Assert.That(elsewhere, Is.EquivalentTo(Allowed));
        });
    }

    /// <summary>Every address of ours that a page names is a file the framework's web carries.</summary>
    [Test]
    public void EveryAddressOfOurs_APageNames_IsAFileThere()
    {
        var ours = ReadAddresses()
            .Where(named => named.Address.StartsWith(OurAddress, StringComparison.Ordinal))
            .ToList();
        var missing = ours
            .Where(named => !File.Exists(Path.Combine(Served, named.Address[OurAddress.Length..])))
            .Select(named => $"{named.Site}: {named.Address}");

        Assert.Multiple(() =>
        {
            Assert.That(ours.Where(named => IsLayout(named.Address)), Is.Not.Empty,
                "no page was found to name a layout file of ours");
            Assert.That(missing, Is.Empty);
        });
    }

    /// <summary>
    /// Every site takes the sheet of the carried fonts, which names each font file we carry and no other, and shows a
    /// fallback while one loads.
    /// </summary>
    [Test]
    public void EverySite_TakesTheSheet_ThatNamesEveryCarriedFont()
    {
        var sites = FrameworkWebSites.Folders();
        string path = Path.Combine(FrameworkStyles[0], "Styles/web/settings/_fonts.scss");
        Assert.That(File.Exists(path), Is.True, "the sheet is there");
        string sheet = File.ReadAllText(path);
        var named = sheet.Split("@include -face(").Skip(1).Select(rest => $"fonts/{rest.Split('"')[3]}.woff2");
        var lying = CarriedFonts.Select(file => file[..file.LastIndexOf('/')]).Distinct()
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(Served, folder), "*.woff2"))
            .Select(file => Path.GetRelativePath(Served, file).Replace('\\', '/'));
        var without = sites
            .Where(site => !File.ReadAllText(Path.Combine(site, "Styles", "app.scss")).Contains(FontSheetLine))
            .Select(FrameworkWebSites.NameOf);

        Assert.Multiple(() =>
        {
            Assert.That(sites, Has.Count.GreaterThanOrEqualTo(4), "the sites were found");
            Assert.That(without, Is.Empty, "each app.scss takes the sheet");
            Assert.That(named, Is.EquivalentTo(CarriedFonts), "the sheet's files");
            Assert.That(lying, Is.EquivalentTo(CarriedFonts), "the files on disk");
            Assert.That(sheet.Split("@font-face"), Has.Length.EqualTo(2), "one face, drawn for every file");
            Assert.That(sheet, Does.Contain("font-display: swap;"));
        });
    }

    /// <summary>No Sass of the framework's web, the themes or a site fetches from another server.</summary>
    [Test]
    public void NoStyles_FetchFromElsewhere()
    {
        var folders = FrameworkStyles.Concat(FrameworkWebSites.Folders()).ToList();
        var sheets = folders
            .Select(folder => (Folder: folder, Files: ReadSheets(folder).ToList()))
            .ToList();
        var elsewhere = sheets
            .SelectMany(of => of.Files)
            .SelectMany(file => ReadStyleAddresses(File.ReadAllText(file))
                .Where(IsElsewhere)
                .Select(address => $"{Path.GetFileName(file)}: {address}"));

        Assert.Multiple(() =>
        {
            Assert.That(sheets.Where(of => of.Files.Count == 0).Select(of => of.Folder), Is.Empty,
                "each folder's Sass was read");
            Assert.That(elsewhere, Is.Empty);
        });
    }

    /// <summary>A carried file is its maker's, byte for byte.</summary>
    [TestCase("lib/bootstrap/bootstrap.min.css",
        "sha384-QWTKZyjpPEjISv5WaRU9OFeRpok6YctnYmDr5pNlyT2bRjXh0JMhjY6hW+ALEwIH")]
    [TestCase("lib/bootstrap/bootstrap.bundle.min.js",
        "sha384-YvpcrYf0tY3lHB60NNkmXc5s9fDVZLESaAA55NDzOxhy9GkcIdslK1eN7N6jIeHz")]
    [TestCase("lib/highlight/highlight.min.js",
        "sha512-VSPLUv/n1Bmn+4zoxBNwpuFAO3//79I0Aax/qHDx24R47vylPcc9PrHDCqlePwHnh3joiM7/YTQhcXyQAAxvPQ==")]
    [TestCase("lib/highlight/languages/powershell.min.js",
        "sha512-I2sYcyooqG4MUbNURH1azVlcuwqA4uxCFT9tLOXIhrvwrosPpNrE0Zz0AYdjRaGPacIrJTwnTut5CzB6VNc6Hw==")]
    [TestCase("lib/highlight/languages/dockerfile.min.js",
        "sha512-h1yykn3jz+UWHMFSt9H1vNOT8fgC1i7uYBpAckqwcuhoWL16s9Xzsja7blR8SXEul1dOc6kc7AFGuEFfEyk9cw==")]
    [TestCase("fonts/geist/geist-latin.woff2",
        "sha384-tOfKDG7slrKYWpwldbm4WtA1FznOX7wj5pBF8ay9j7fVmyOqKahOgmnsaPH/35Rh")]
    [TestCase("fonts/geist/geist-latin-ext.woff2",
        "sha384-SbY0HmKyF7Y5RtP5s7Hx15oXLhMwA4T6j2458o3MNGE6PQQJOwUVJps3G7Sd/hsf")]
    [TestCase("fonts/geist-mono/geist-mono-latin.woff2",
        "sha384-RVJo9B5Jc+P3Ui7wi5DRbBmgJIXrBsLbQY3LzTpIDB4qGB2vU9eFtN0B0zWEu/JL")]
    [TestCase("fonts/geist-mono/geist-mono-latin-ext.woff2",
        "sha384-jD+2tV8PS0ZpEIfiAhBqoCBwVMpmiMHRKP4tlQ4zx8YgACGy5A+J+UQlKh0a+z65")]
    [TestCase("fonts/geist-mono/geist-mono-symbols.woff2",
        "sha384-aX5Q+/q04jYtOh47yjtEY5w8d3foriFN9lBrZRkfXy5gg96QYD8KOcCKL4PlH4iX")]
    [TestCase("fonts/google-sans/google-sans-latin.woff2",
        "sha384-A9/kkX/br+07yZk/Ry63vLPZRnTlizZAm+AI5Y7+7h3jI0Shrmk3VotlvDpPRzPs")]
    [TestCase("fonts/google-sans/google-sans-latin-ext.woff2",
        "sha384-ABfaSQlxYe1zqA/+uP/pS6Do1uA7rdDkrCaB/LvuWFt/CKjwwEt/C1OTS5J6rtru")]
    public void ACarriedFile_HasItsFingerprint(string file, string fingerprint)
    {
        string path = Path.Combine(Served, file);
        Assert.That(File.Exists(path), Is.True, $"{file} is carried");

        Assert.That(Fingerprint(File.ReadAllBytes(path), fingerprint), Is.EqualTo(fingerprint));
    }

    /// <summary>Each maker's licence travels beside the files.</summary>
    [TestCase("lib/bootstrap/LICENSE-bootstrap.txt", "The Bootstrap Authors")]
    [TestCase("lib/bootstrap/LICENSE-popper.txt", "Federico Zivolo")]
    [TestCase("lib/highlight/LICENSE-highlight.txt", "Ivan Sagalaev")]
    [TestCase("fonts/geist/OFL.txt", "The Geist Project Authors")]
    [TestCase("fonts/geist-mono/OFL.txt", "The Geist Project Authors")]
    [TestCase("fonts/google-sans/OFL.txt", "The Google Sans Project Authors")]
    public void ACarriedLicence_IsThere(string file, string holder)
    {
        string path = Path.Combine(Served, file);
        Assert.That(File.Exists(path), Is.True, $"{file} is carried");

        Assert.That(File.ReadAllText(path), Does.Contain(holder));
    }

    /// <summary>Every address each site's page links or lists, with the site's name.</summary>
    private static List<(string Site, string Address)> ReadAddresses() =>
    [
        .. FrameworkWebSites.Folders()
            .Select(folder => (Folder: folder, Page: Path.Combine(folder, "wwwroot", "index.html")))
            .Where(site => File.Exists(site.Page))
            .SelectMany(site => ReadLinked(File.ReadAllText(site.Page))
                .Select(address => (Path.GetFileName(site.Folder), address)))
    ];

    /// <summary>Every address a page links or lists.</summary>
    private static IEnumerable<string> ReadLinked(string page) =>
        Linking.SelectMany(attribute => page.Split(attribute).Skip(1).Select(rest => rest.Split('"')[0]));

    /// <summary>A project's Sass, what a build wrote left out.</summary>
    private static IEnumerable<string> ReadSheets(string project) =>
        Directory.EnumerateFiles(project, "*.scss", SearchOption.AllDirectories)
            .Where(file => !file.Replace('\\', '/').Contains("/obj/") && !file.Replace('\\', '/').Contains("/bin/"));

    /// <summary>Every address a stylesheet fetches, by <c>url(</c> or by <c>@import</c>.</summary>
    private static IEnumerable<string> ReadStyleAddresses(string sheet) =>
        sheet.Split("url(").Skip(1).Select(rest => rest.Split(')')[0])
            .Concat(sheet.Split("@import ").Skip(1).Select(rest => rest.Split(';')[0]))
            .Select(address => address.Trim().Trim('"', '\''));

    /// <summary>An address with a server of its own is another's.</summary>
    private static bool IsElsewhere(string address) =>
        address.StartsWith("//", StringComparison.Ordinal)
        || address.StartsWith("http:", StringComparison.Ordinal)
        || address.StartsWith("https:", StringComparison.Ordinal);

    /// <summary>Whether an address is Bootstrap's or highlight.js's.</summary>
    private static bool IsLayout(string address) =>
        address.Contains("bootstrap", StringComparison.OrdinalIgnoreCase)
        || address.Contains("highlight", StringComparison.OrdinalIgnoreCase);

    /// <summary>The file's fingerprint, by the same hash as the one it is held to.</summary>
    private static string Fingerprint(byte[] bytes, string held)
    {
        string kind = held.Split('-')[0];
        byte[] hash = kind == "sha384" ? SHA384.HashData(bytes) : SHA512.HashData(bytes);
        return $"{kind}-{Convert.ToBase64String(hash)}";
    }
}
