using LouisAgent.Core.Tests.Layout.Reading;

namespace LouisAgent.Core.Tests.Projects;

/// <summary>
/// Core ships no browser binary, no tracer, no database driver and no MCP client: its project file names neither
/// PuppeteerSharp, an OpenTelemetry package, MongoDB's driver nor a ModelContextProtocol package; those are
/// <c>LouisAgent.Core.Web</c>'s, <c>LouisAgent.Core.Telemetry</c>'s, <c>LouisAgent.Core.Audit.Mongo</c>'s and
/// <c>LouisAgent.Core.Mcp</c>'s, which a host opts into.
/// </summary>
public class CorePackagesTests
{
    /// <summary>
    /// The packages a project file names, its own items only. A package counts by its id, so a friend assembly such
    /// as <c>LouisAgent.Core.Anthropic</c>, which carries a package's word in its name, is no package.
    /// </summary>
    private static IEnumerable<Dependency> PackagesOf(string path) =>
        ProjectFile.Parse(File.ReadAllText(Path.Combine(TestPaths.RepoRoot, path)), path).Dependencies
            .Where(dependency => dependency.Kind == DependencyKind.PackageReference);

    /// <summary>Core names no package of a provider, a browser, a tracer or a database, nor one under its id.</summary>
    [TestCase("PuppeteerSharp")]
    [TestCase("OpenTelemetry")]
    [TestCase("Anthropic")]
    [TestCase("OllamaSharp")]
    [TestCase("Microsoft.Extensions.AI.OpenAI")]
    [TestCase("MongoDB.Driver")]
    [TestCase("ModelContextProtocol")]
    public void Core_NamesNoPackageOf(string package) =>
        Assert.That(PackagesOf("src/engine/LouisAgent.Core/LouisAgent.Core.csproj")
            .Where(dependency => dependency.Reaches(package)), Is.Empty);

    /// <summary>Each such package lives in the library on core that a host opts into.</summary>
    [TestCase("src/engine/LouisAgent.Core.Web/LouisAgent.Core.Web.csproj", "PuppeteerSharp")]
    [TestCase("src/engine/LouisAgent.Core.Telemetry/LouisAgent.Core.Telemetry.csproj", "OpenTelemetry")]
    [TestCase("src/engine/LouisAgent.Core.Anthropic/LouisAgent.Core.Anthropic.csproj", "Anthropic")]
    [TestCase("src/engine/LouisAgent.Core.Ollama/LouisAgent.Core.Ollama.csproj", "OllamaSharp")]
    [TestCase("src/engine/LouisAgent.Core.OpenAi/LouisAgent.Core.OpenAi.csproj", "Microsoft.Extensions.AI.OpenAI")]
    [TestCase("src/engine/LouisAgent.Core.Audit.Mongo/LouisAgent.Core.Audit.Mongo.csproj", "MongoDB.Driver")]
    [TestCase("src/engine/LouisAgent.Core.Mcp/LouisAgent.Core.Mcp.csproj", "ModelContextProtocol")]
    public void TheLibraryOnCore_IsWhereThePackageLives(string project, string package) =>
        Assert.That(PackagesOf(project).Where(dependency => dependency.Reaches(package)), Is.Not.Empty);
}
