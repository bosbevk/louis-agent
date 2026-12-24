using System.Security.Cryptography;

namespace LouisAgent.Web.Tests.Rules.Sites;

/// <summary>
/// A site's layout files come from our own address: Bootstrap and highlight.js are carried in the framework's web,
/// unchanged, each with its licence. So a page keeps its look with no other server reachable.
/// </summary>
public class SitesCarryTheirLayoutTests
{
    /// <summary>The address the framework's web is served under.</summary>
    private const string OurAddress = "_content/LouisAgent.Web/";

    /// <summary>The folder those addresses are served from.</summary>
    private static readonly string Served = Path.Combine(TestPaths.RepoRoot, "src/web/LouisAgent.Web/wwwroot");

    /// <summary>The attributes by which a page links or lists a file, each up to its value.</summary>
    private static readonly string[] Linking = ["href=\"", "src=\""];

    /// <summary>No site's page fetches Bootstrap or highlight.js from another server.</summary>
    [Test]
    public void NoSitesPage_FetchesItsLayoutFromElsewhere()
    {
        var addresses = ReadAddresses();
        var elsewhere = addresses
            .Where(named => IsElsewhere(named.Address) && IsLayout(named.Address))
            .Select(named => $"{named.Site}: {named.Address}");

        Assert.Multiple(() =>
        {
            Assert.That(addresses.Select(named => named.Site).Distinct().Count(), Is.GreaterThanOrEqualTo(4),
                "the sites' pages were read");
            Assert.That(elsewhere, Is.Empty);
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

    /// <summary>A carried file is its maker's, byte for byte.</summary>
    [TestCase("bootstrap/bootstrap.min.css",
        "sha384-QWTKZyjpPEjISv5WaRU9OFeRpok6YctnYmDr5pNlyT2bRjXh0JMhjY6hW+ALEwIH")]
    [TestCase("bootstrap/bootstrap.bundle.min.js",
        "sha384-YvpcrYf0tY3lHB60NNkmXc5s9fDVZLESaAA55NDzOxhy9GkcIdslK1eN7N6jIeHz")]
    [TestCase("highlight/highlight.min.js",
        "sha512-VSPLUv/n1Bmn+4zoxBNwpuFAO3//79I0Aax/qHDx24R47vylPcc9PrHDCqlePwHnh3joiM7/YTQhcXyQAAxvPQ==")]
    [TestCase("highlight/languages/powershell.min.js",
        "sha512-I2sYcyooqG4MUbNURH1azVlcuwqA4uxCFT9tLOXIhrvwrosPpNrE0Zz0AYdjRaGPacIrJTwnTut5CzB6VNc6Hw==")]
    [TestCase("highlight/languages/dockerfile.min.js",
        "sha512-h1yykn3jz+UWHMFSt9H1vNOT8fgC1i7uYBpAckqwcuhoWL16s9Xzsja7blR8SXEul1dOc6kc7AFGuEFfEyk9cw==")]
    public void ACarriedFile_HasItsFingerprint(string file, string fingerprint)
    {
        string path = Path.Combine(Served, "lib", file);
        Assert.That(File.Exists(path), Is.True, $"{file} is carried");

        Assert.That(Fingerprint(File.ReadAllBytes(path), fingerprint), Is.EqualTo(fingerprint));
    }

    /// <summary>Each maker's licence travels beside the files.</summary>
    [TestCase("bootstrap/LICENSE-bootstrap.txt", "The Bootstrap Authors")]
    [TestCase("bootstrap/LICENSE-popper.txt", "Federico Zivolo")]
    [TestCase("highlight/LICENSE-highlight.txt", "Ivan Sagalaev")]
    public void ACarriedLicence_IsThere(string file, string holder)
    {
        string path = Path.Combine(Served, "lib", file);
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

    /// <summary>An address with a server of its own is another's.</summary>
    private static bool IsElsewhere(string address) =>
        address.StartsWith("//", StringComparison.Ordinal) || address.Contains("://", StringComparison.Ordinal);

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
