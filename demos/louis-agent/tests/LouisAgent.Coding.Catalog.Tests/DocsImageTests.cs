using Microsoft.Extensions.Configuration;

namespace LouisAgent.Coding.Tests;

/// <summary>
/// The expert's docs travel with the app: the image carries the repo's docs laid out as the repo lays them, so their
/// links hold, with the films left out, and every way the app runs names the docs root.
/// </summary>
/// <remarks>Plain string checks on the files' lines, no regex (ADR 0057).</remarks>
public class DocsImageTests
{
    /// <summary>The coding API's program, whose settings files name the root.</summary>
    private const string Api = "demos/louis-agent/hosts/LouisAgent.CodingApi";

    /// <summary>A file's lines, each trimmed.</summary>
    private static string[] Lines(string path) =>
        File.ReadAllLines(Path.Combine(TestPaths.RepoRoot, path)).Select(line => line.Trim()).ToArray();

    /// <summary>The image copies each docs folder to its repo path under /app/docs, and drops the films.</summary>
    [TestCase("COPY --from=build /src/src/docs/ /app/docs/src/docs/")]
    [TestCase("COPY --from=build /src/demos/louis-agent/docs/ /app/docs/demos/louis-agent/docs/")]
    [TestCase("COPY --from=build /src/packs/docs/ /app/docs/packs/docs/")]
    [TestCase("RUN rm -rf /app/docs/src/docs/films")]
    public void TheImage_CarriesTheDocs(string line) =>
        Assert.That(Lines("demos/louis-agent/docker/images/Dockerfile.api"), Does.Contain(line));

    /// <summary>
    /// Every way the API runs names the docs root: the repo on the PC, mounted as the workspace in compose, and the
    /// image's own copy anywhere else.
    /// </summary>
    [TestCase("appsettings.Development.json", "../../../..")]
    [TestCase("appsettings.Docker.json", "/workspace")]
    [TestCase("appsettings.Production.json", "/app/docs")]
    public void EveryWayTheApiRuns_NamesTheDocsRoot(string file, string root)
    {
        var settings = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(TestPaths.RepoRoot, Api, file))
            .Build();

        Assert.That(settings["Packs:Docs:Root"], Is.EqualTo(root));
    }
}
