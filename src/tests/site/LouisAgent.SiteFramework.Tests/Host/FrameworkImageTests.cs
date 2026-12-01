using Microsoft.Extensions.Configuration;

namespace LouisAgent.SiteFramework.Tests.Host;

/// <summary>
/// The framework's image carries the docs the framework Orbi reads, laid out as the repo lays them so
/// their links hold, and its host is given the settings the public Orbi's is: the model, the door open to its agent,
/// and its words paced once, by the server; on the PC as in a local run.
/// </summary>
/// <remarks>Plain string checks on the files' lines, no regex (ADR 0057).</remarks>
public class FrameworkImageTests
{
    /// <summary>Azure's mirror of Ubuntu's packages, as the image's line swaps it in.</summary>
    private const string AzuresMirror = "#http://azure.archive.ubuntu.com/ubuntu/#";

    /// <summary>The file the base image lists its package servers in, as the image's next line names it.</summary>
    private const string UbuntusSources = @"/etc/apt/sources.list.d/ubuntu.sources \";

    /// <summary>A file's lines, each trimmed.</summary>
    private static string[] Lines(string path) =>
        File.ReadAllLines(Path.Combine(TestPaths.RepoRoot, path)).Select(line => line.Trim()).ToArray();

    /// <summary>The image carries the docs, without the films, and says where they are.</summary>
    [TestCase("COPY --from=build /src/README.md /src/ROADMAP.md /app/docs/")]
    [TestCase("COPY --from=build /src/src/docs/ /app/docs/src/docs/")]
    [TestCase("COPY --from=build /src/demos/louis-agent/docs/ /app/docs/demos/louis-agent/docs/")]
    [TestCase("COPY --from=build /src/packs/docs/ /app/docs/packs/docs/")]
    [TestCase("RUN rm -rf /app/docs/src/docs/films")]
    [TestCase("ENV Packs__Docs__Root=/app/docs")]
    public void TheImage_CarriesTheDocs(string line) =>
        Assert.That(Lines("src/site/docker/Dockerfile.framework"), Does.Contain(line));

    /// <summary>
    /// The image takes its packages from Azure's mirror of Ubuntu's, named before anything is installed, so it
    /// builds while Ubuntu's own servers don't answer.
    /// </summary>
    [Test]
    public void TheImage_InstallsItsPackages_FromAzuresMirror()
    {
        string[] image = Lines("src/site/docker/Dockerfile.framework");
        int mirror = Array.FindIndex(image, line => line.Contains(AzuresMirror, StringComparison.Ordinal));
        int install = Array.FindIndex(image, line => line.Contains("apt-get update", StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(mirror, Is.GreaterThanOrEqualTo(0), "the image names Azure's mirror");
            Assert.That(image.ElementAtOrDefault(mirror + 1), Is.EqualTo(UbuntusSources), "in the list apt reads");
            Assert.That(install, Is.GreaterThan(mirror), "before it installs anything");
        });
    }

    /// <summary>
    /// The compose service gives the host the model, the open door to the framework Orbi at the cap the live site
    /// has, 20 sessions a day, and pacing; and a data folder of its own on the PC, where its evals keep their runs and
    /// their recordings.
    /// </summary>
    [TestCase("- path: ../config/.env.anthropic")]
    [TestCase("OPEN_IDENTITIES: louis-agent-framework")]
    [TestCase("OPEN_SESSIONS_PER_DAY: \"20\"")]
    [TestCase("STREAM_PACE: 'on'")]
    [TestCase("Evals__DataFolder: /data")]
    [TestCase("REPLAY_DIRECTORY: /data/recordings")]
    [TestCase("- ../data/framework:/data")]
    public void TheService_RunsTheFrameworkOrbi(string line)
    {
        string[] compose = Lines("src/site/docker/docker-compose.yml");
        int framework = Array.IndexOf(compose, "framework:");

        Assert.That(compose.Skip(framework), Does.Contain(line));
    }

    /// <summary>
    /// A local run reads the repo's docs, opens the same door at the same cap, and keeps its evals' data in the same
    /// folder the container mounts, from the program's development settings, so a debug run sees what the image does.
    /// </summary>
    [TestCase("Packs:Docs:Root", "../../..")]
    [TestCase("Api:Door:Identities:0", "louis-agent-framework")]
    [TestCase("Api:Door:SessionsPerDay", "20")]
    [TestCase("Evals:DataFolder", "../data/framework")]
    [TestCase("Agent:ReplayDirectory", "../data/framework/recordings")]
    public void ALocalRun_ReadsTheDocs_AndOpensTheDoor(string key, string value)
    {
        var development = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(TestPaths.RepoRoot,
                "src/site/LouisAgent.SiteFrameworkApi/appsettings.Development.json"))
            .Build();

        Assert.That(development[key], Is.EqualTo(value));
    }
}
