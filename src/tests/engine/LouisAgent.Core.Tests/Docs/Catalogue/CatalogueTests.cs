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
    private static readonly string[] ToolRoots = ["src/engine", "packs/tools"];

    /// <summary>The folders whose source maps the routes: the framework's hosts and the sites'.</summary>
    private static readonly string[] RouteRoots = ["src/hosts", "src/site"];

    /// <summary>The folders that hold a project which may be a package.</summary>
    private static readonly string[] ProjectRoots = ["src", "packs", "demos"];

    /// <summary>The verbs a route is mapped with, as ASP.NET names its methods: <c>MapGet</c> and the rest.</summary>
    private static readonly string[] Verbs = ["Get", "Post", "Put", "Delete", "Patch"];

    /// <summary>The attribute every tool carries, so a tool is found by it.</summary>
    private const string ToolMark = "ToolEffect";

    /// <summary>Every pack in <c>packs/tools</c> is named by its project.</summary>
    [Test]
    public void EveryPack_IsInTheCatalogue()
    {
        var names = CatalogueText.Read().Names;
        var missing = Directory.GetDirectories(Path.Combine(TestPaths.RepoRoot, "packs/tools"))
            .Select(Path.GetFileName)
            .Where(pack => !names.Contains(pack!));

        Assert.That(missing, Is.Empty, "a pack the catalogue doesn't name, in packs-and-identities.md");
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

        Assert.That(missing, Is.Empty, "a tool the catalogue doesn't name");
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

        Assert.That(missing, Is.Empty, "a package the catalogue doesn't name, in infrastructure.md");
    }

    /// <summary>
    /// Every route the hosts map is in the catalogue as its verb and its whole address, such as
    /// <c>GET /v1/sessions/{id}</c>. A route is mapped inside its group, so the catalogue's address ends with it.
    /// </summary>
    [Test]
    public void EveryRoute_IsInTheCatalogue()
    {
        var routes = CatalogueText.Read().Routes;
        var missing = RouteRoots.SelectMany(ProjectSources.Of)
            .Where(file => !file.Path.Contains("/tests/"))
            .SelectMany(file => RoutesIn(file.Text).Select(route => (file.Path, Route: route)))
            .Where(found => !routes.Any(named => named.Verb == found.Route.Verb
                                                 && named.Address.EndsWith(found.Route.Address)))
            .Select(found => $"{found.Path}: {found.Route.Verb} {found.Route.Address}");

        Assert.That(missing, Is.Empty, "a route the catalogue doesn't name, in hosts-and-api.md");
    }

    /// <summary>A tool is a method that declares its effect, and nothing else is one.</summary>
    [TestCase("class T { [ToolEffect(ReadOnly = true)] public string Calculate(string[] sums) => \"\"; }", "Calculate")]
    [TestCase("class T { [Description(\"x\")] public string Helper() => \"\"; }", null)]
    public void ATool_IsFoundByItsEffect(string source, string? tool)
    {
        var found = ToolsIn(source);

        Assert.That(found, tool is null ? Is.Empty : Is.EqualTo(new[] { tool }));
    }

    /// <summary>A route is a map call with its address written out, its verb said the way HTTP says it.</summary>
    [TestCase("class E { void M(G g) { g.MapPost(\"/sessions/{id}/cancel\", H.Cancel); } }", "POST",
        "/sessions/{id}/cancel")]
    [TestCase("class E { void M(G g) { g.MapGroup(\"/admin\"); } }", null, null)]
    public void ARoute_IsFoundByItsMapCall(string source, string? verb, string? address)
    {
        var found = RoutesIn(source);

        Assert.That(found, verb is null ? Is.Empty : Is.EqualTo(new[] { new CatalogueRoute(verb, address!) }));
    }

    /// <summary>The tools a piece of source declares, by the names the model calls them.</summary>
    private static IEnumerable<string> ToolsIn(string source) =>
        CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Where(method => method.AttributeLists.SelectMany(list => list.Attributes)
                .Any(attribute => attribute.Name.ToString().Split('.')[^1] == ToolMark))
            .Select(method => method.Identifier.Text);

    /// <summary>The routes a piece of source maps with its address written out, each with its verb.</summary>
    private static IEnumerable<CatalogueRoute> RoutesIn(string source) =>
        CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Select(RouteOf)
            .OfType<CatalogueRoute>();

    /// <summary>The route one call maps, when it is a map call with its address written out.</summary>
    private static CatalogueRoute? RouteOf(InvocationExpressionSyntax call)
    {
        if (call.Expression is not MemberAccessExpressionSyntax access) return null;

        string? verb = Verbs.FirstOrDefault(name => access.Name.Identifier.Text == $"Map{name}");
        if (verb is null) return null;

        var first = call.ArgumentList.Arguments.FirstOrDefault()?.Expression;
        if (first is not LiteralExpressionSyntax address) return null;
        return new CatalogueRoute(verb.ToUpperInvariant(), address.Token.ValueText);
    }
}
