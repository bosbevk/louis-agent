using System.Text.Json;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LouisAgent.Core.Tests.Docs.Catalogue;

/// <summary>
/// The feature catalogue names every pack, every tool, every package and every route of the API. One added to the
/// code and not to the catalogue fails here, so the catalogue keeps up with what is built.
/// </summary>
public class CatalogueTests
{
    /// <summary>The folders whose source holds the tools: the engine's own and the packs'.</summary>
    private static readonly string[] ToolRoots = ["src/engine", PacksRoot];

    /// <summary>The folder that holds every pack, one project each.</summary>
    private const string PacksRoot = "packs/tools";

    /// <summary>
    /// The route tables the hosts' tests pin: the API on its own, the accounts, and the site's program with every
    /// part it adds.
    /// </summary>
    private static readonly string[] RouteSnapshots =
    [
        "src/tests/hosts/LouisAgent.Api.Tests/Endpoints/Routing/ApiRoutesSnapshot.json",
        "src/tests/hosts/LouisAgent.Accounts.IntegrationTests/Endpoints/AccountsRoutesSnapshot.json",
        "src/tests/site/LouisAgent.Site.Tests/Host/Builder/SiteApiRoutesSnapshot.json"
    ];

    /// <summary>The folders that hold a project which may be a package.</summary>
    private static readonly string[] ProjectRoots = ["src", "packs", "demos"];

    /// <summary>The attribute every tool carries, so a tool is found by it.</summary>
    private const string ToolMark = "ToolEffect";

    /// <summary>Every pack in <c>packs/tools</c> is named by its project.</summary>
    [Test]
    public void EveryPack_IsInTheCatalogue()
    {
        var names = CatalogueText.Read().Names;
        var missing = Directory.GetDirectories(Path.Combine(TestPaths.RepoRoot, PacksRoot))
            .Select(Path.GetFileName)
            .Where(pack => !names.Contains(pack!));

        Assert.That(missing, Is.Empty, "a pack no page of the catalogue names; its row is in packs-and-identities.md");
    }

    /// <summary>Every tool the engine or a pack offers the model is named by its own name.</summary>
    [Test]
    public void EveryTool_IsInTheCatalogue()
    {
        var names = CatalogueText.Read().Names;
        var missing = ToolRoots.SelectMany(ProjectSources.Of)
            .Where(file => !file.Path.Contains("/tests/"))
            .SelectMany(file => ToolsIn(file.Text).Select(tool => (file.Path, Tool: tool)))
            .Where(found => !names.Contains(found.Tool))
            .Select(found => $"{found.Path}: {found.Tool}");

        Assert.That(missing, Is.Empty, "a tool no page of the catalogue names; its pack's row is in packs-and-identities.md");
    }

    /// <summary>Every project that says it is a package is named by its project name.</summary>
    [Test]
    public void EveryPackage_IsInTheCatalogue()
    {
        var names = CatalogueText.Read().Names;
        var missing = ProjectRoots
            .SelectMany(root => Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, root), "*.csproj",
                SearchOption.AllDirectories))
            .Where(project => File.ReadAllText(project).Contains("<IsPackable>true</IsPackable>"))
            .Select(Path.GetFileNameWithoutExtension)
            .Where(package => !names.Contains(package!));

        Assert.That(missing, Is.Empty, "a package no page of the catalogue names; its row is in infrastructure.md");
    }

    /// <summary>
    /// Every route in the hosts' route snapshots is in the catalogue as its verb and its whole address, such as
    /// <c>GET /v1/sessions/{id}</c>. The snapshots are the route tables the hosts' own tests hold to what runs.
    /// </summary>
    [Test]
    public void EveryRoute_IsInTheCatalogue()
    {
        var named = CatalogueText.Read().Routes.ToHashSet();
        var missing = RouteSnapshots
            .SelectMany(snapshot => RoutesOf(snapshot).Select(route => (Snapshot: snapshot, Route: route)))
            .Where(found => !named.Contains(found.Route))
            .Select(found => $"{found.Snapshot}: {found.Route.Verb} {found.Route.Address}");

        Assert.That(missing, Is.Empty, "a route no page of the catalogue names; its row is in hosts-and-api.md");
    }

    /// <summary>A tool is a method that declares its effect, and nothing else is one.</summary>
    [TestCase("class T { [ToolEffect(ReadOnly = true)] public string Calculate(string[] sums) => \"\"; }", "Calculate")]
    [TestCase("class T { [Description(\"x\")] public string Helper() => \"\"; }", null)]
    public void ATool_IsFoundByItsEffect(string source, string? tool)
    {
        var found = ToolsIn(source);

        Assert.That(found, tool is null ? Is.Empty : Is.EqualTo(new[] { tool }));
    }

    /// <summary>
    /// A route reads the same from a snapshot's line and from the catalogue: who may call it, a closing slash and a
    /// query are left off, and text that names no verb is no route.
    /// </summary>
    [TestCase("POST /v1/sessions/{id}/cancel (Key)", "POST", "/v1/sessions/{id}/cancel")]
    [TestCase("DELETE /account/ (cookie)", "DELETE", "/account")]
    [TestCase("GET /v1/site/places?q=", "GET", "/v1/site/places")]
    [TestCase("ANY /v1/{**path}", "ANY", "/v1/{**path}")]
    [TestCase("LouisAgent.Core", null, null)]
    public void ARoute_ReadsTheSameEverywhere(string text, string? verb, string? address)
    {
        bool read = CatalogueRoute.TryParse(text, out var route);

        Assert.That(read ? route : null, Is.EqualTo(verb is null ? null : new CatalogueRoute(verb, address!)));
    }

    /// <summary>The tools a piece of source declares, by the names the model calls them.</summary>
    private static IEnumerable<string> ToolsIn(string source) =>
        CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Where(method => method.AttributeLists.SelectMany(list => list.Attributes)
                .Any(attribute => attribute.Name.ToString().Split('.')[^1] == ToolMark))
            .Select(method => method.Identifier.Text);

    /// <summary>The routes one snapshot file holds, each line read as a route.</summary>
    private static IEnumerable<CatalogueRoute> RoutesOf(string snapshot)
    {
        var lines = JsonSerializer.Deserialize<string[]>(File.ReadAllText(Path.Combine(TestPaths.RepoRoot, snapshot)));
        foreach (string line in lines ?? [])
            if (CatalogueRoute.TryParse(line, out var route))
                yield return route;
    }
}
