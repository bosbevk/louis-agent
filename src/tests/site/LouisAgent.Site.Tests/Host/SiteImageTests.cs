using LouisAgent.Testing.Containers;
using Microsoft.Extensions.Configuration;

namespace LouisAgent.Site.Tests.Host;

/// <summary>
/// The framework's site runs from an image of its own: its host, the docs the guide reads, laid out as the repo
/// lays them so their links hold, and the price tables its ledger reads; on the PC, on 127.0.0.1:5080 only, where the
/// review copy has always been.
/// </summary>
/// <remarks>Plain string checks on the files' lines, no regex (ADR 0057).</remarks>
public class SiteImageTests
{
    /// <summary>Azure's mirror of Ubuntu's packages, as the image's line swaps it in.</summary>
    private const string AzuresMirror = "#http://azure.archive.ubuntu.com/ubuntu/#";

    /// <summary>The file the base image lists its package servers in, as the image's next line names it.</summary>
    private const string UbuntusSources = @"/etc/apt/sources.list.d/ubuntu.sources \";

    /// <summary>The sites' compose file, from the repository's root.</summary>
    private const string Compose = "src/site/docker/docker-compose.yml";

    /// <summary>A file's lines, each trimmed.</summary>
    private static string[] Lines(string path) =>
        File.ReadAllLines(Path.Combine(TestPaths.RepoRoot, path)).Select(line => line.Trim()).ToArray();

    /// <summary>The image publishes the site's host, carries the docs and the price tables, and starts it.</summary>
    [TestCase(
        "RUN dotnet publish \"src/site/LouisAgent.SiteApi/LouisAgent.SiteApi.csproj\" -c Release -o /app/publish")]
    [TestCase("COPY --from=build /src/src/docs/ /app/docs/src/docs/")]
    [TestCase("COPY --from=build /src/packs/docs/ /app/docs/packs/docs/")]
    [TestCase("RUN rm -rf /app/docs/src/docs/films")]
    [TestCase("COPY --from=build /src/src/site/config/prices.json /src/src/site/config/rates.json /app/config/")]
    [TestCase("ENTRYPOINT [\"dotnet\", \"LouisAgent.SiteApi.dll\"]")]
    public void TheImage_CarriesTheSite(string line) =>
        Assert.That(Lines("src/site/docker/Dockerfile"), Does.Contain(line));

    /// <summary>
    /// The image takes its packages from Azure's mirror of Ubuntu's, named before anything is installed, so it
    /// builds while Ubuntu's own servers don't answer.
    /// </summary>
    [Test]
    public void TheImage_InstallsItsPackages_FromAzuresMirror()
    {
        string[] image = Lines("src/site/docker/Dockerfile");
        int mirror = Array.FindIndex(image, line => line.Contains(AzuresMirror, StringComparison.Ordinal));
        int install = Array.FindIndex(image, line => line.Contains("apt-get update", StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(mirror, Is.GreaterThanOrEqualTo(0), "the image names Azure's mirror");
            Assert.That(image.ElementAtOrDefault(mirror + 1), Is.EqualTo(UbuntusSources), "in the list apt reads");
            Assert.That(install, Is.GreaterThan(mirror), "before it installs anything");
        });
    }

    /// <summary>On the PC the site answers on 127.0.0.1:5080, the review copy's address, and nowhere else.</summary>
    [Test]
    public void TheSite_IsTheReviewCopy_OnThisPCOnly() =>
        Assert.That(Lines("src/site/docker/docker-compose.yml"),
            Does.Contain("- \"127.0.0.1:${SITE_PORT:-5080}:8080\""));

    /// <summary>
    /// Each site's container keeps its audit record in a named volume of its own, mounted at /audit beside its logs
    /// and never under them, so no folder's record has a writer on Windows and one in Linux at once, and no rename in
    /// the logs folder moves it.
    /// </summary>
    [TestCase("site", "site-audit")]
    [TestCase("framework", "framework-audit")]
    public void EachSitesContainer_MountsItsAuditVolumeInAPlaceOfItsOwn(string service, string volume)
    {
        string compose = Path.Combine(TestPaths.RepoRoot, Compose);
        var mounts = ComposeMounts.Of(compose, service);
        var declared = Lines(Compose).Skip(Array.LastIndexOf(Lines(Compose), "volumes:"));

        Assert.Multiple(() =>
        {
            Assert.That(mounts, Does.Contain((volume, "/audit")));
            Assert.That(mounts.Select(mount => mount.Target), Does.Contain("/logs").And.Not.Contain("/logs/audit"));
            Assert.That(declared, Does.Contain($"{volume}:"));
        });
    }

    /// <summary>
    /// No site's container mounts one folder beneath another it mounts, so a rename in the outer folder can never move
    /// where the inner one is mounted when the container next starts.
    /// </summary>
    [Test]
    public void NoService_MountsOneFolderBeneathAnother()
    {
        string compose = Path.Combine(TestPaths.RepoRoot, Compose);

        var nested =
            from service in ComposeMounts.Services(compose)
            let targets = ComposeMounts.Of(compose, service).Select(mount => mount.Target).ToList()
            from inner in targets
            from outer in targets
            where inner.StartsWith($"{outer.TrimEnd('/')}/", StringComparison.Ordinal)
            select $"{service}: {inner} under {outer}";

        Assert.That(nested, Is.Empty);
    }

    /// <summary>
    /// In its container the site shows costs in rand, on the PC as in Azure: the same culture, so the guide's line
    /// under an answer reads R, not the dollars it is charged in. And it paces the guide's words, so they are paced
    /// once, by the server, and the page leaves its own pacer off. Each holds the docs and the price tables the image
    /// carries.
    /// </summary>
    [TestCase("Agent:HostCulture", "en-ZA")]
    [TestCase("Agent:StreamPace", "True")]
    [TestCase("Packs:Docs:Root", "/app/docs")]
    [TestCase("Agent:PricesFile", "/app/config/prices.json")]
    [TestCase("Agent:RatesFile", "/app/config/rates.json")]
    public void TheSite_IsTheSame_OnThePCAsInAzure(string key, string value)
    {
        var docker = SettingsOf("appsettings.Docker.json");
        var azure = SettingsOf("appsettings.Production.json");

        Assert.That((docker[key], azure[key]), Is.EqualTo((value, value)));
    }

    /// <summary>One of the site program's settings files, read as its host reads it.</summary>
    private static IConfiguration SettingsOf(string file) =>
        new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(TestPaths.RepoRoot, "src/site/LouisAgent.SiteApi", file))
            .Build();

    /// <summary>The coding agent's API moves aside to 5082, so the two run together.</summary>
    [Test]
    public void TheCodingApi_MovesTo5082() =>
        Assert.That(Lines("demos/louis-agent/docker/docker-compose.yml"),
            Does.Contain("- \"127.0.0.1:${API_PORT:-5082}:8080\""));
}
