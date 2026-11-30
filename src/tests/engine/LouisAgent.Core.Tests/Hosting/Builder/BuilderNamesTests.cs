using LouisAgent.Core.Hosting.Builder;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LouisAgent.Core.Tests.Hosting.Builder;

/// <summary>
/// F140.1, Louis's rule (2026-11-29): "use bare names for configuring host parts and Add for registering
/// agents, packs and identities into the agent catalogue. Don't let the distinction drift based on personal naming
/// preference." Every method the builder has, and every extension on it in the repo's source, is held to it: a method
/// named <c>Add…</c> adds to the catalogue, and a bare one doesn't.
/// </summary>
public class BuilderNamesTests
{
    /// <summary>The folders whose source is read: the framework, the packs and the demos, not the tests.</summary>
    private static readonly string[] Roots =
    [
        "src/engine", "src/hosts", "src/web", "src/site", "src/evals", "src/tools", "packs/tools", "packs/web", "demos"
    ];

    /// <summary>The builder's own members that add to the catalogue.</summary>
    private static readonly string[] CatalogueMembers =
    [
        nameof(LouisAgentBuilder.AddCatalog), nameof(LouisAgentBuilder.AddPack), nameof(LouisAgentBuilder.AddIdentity)
    ];

    /// <summary>The builder's own <c>Add…</c> members are exactly the ones that add to the catalogue.</summary>
    [Test]
    public void TheBuildersOwnAddMembers_AreTheCataloguesOnes()
    {
        var added = typeof(LouisAgentBuilder).GetMethods()
            .Where(method => method.ReturnType == typeof(LouisAgentBuilder) && method.Name.StartsWith("Add"))
            .Select(method => method.Name).Distinct();

        Assert.That(added, Is.EquivalentTo(CatalogueMembers));
    }

    /// <summary>
    /// The builder's own bare members are parts of the host: none of them touches what the catalogue is built from.
    /// </summary>
    [Test]
    public void TheBuildersOwnBareMembers_LeaveTheCatalogueAlone()
    {
        var source = File.ReadAllText(Path.Combine(TestPaths.RepoRoot,
            "src/engine/LouisAgent.Core/Hosting/Builder/LouisAgentBuilder.cs"));
        string[] catalogueFields = ["_whole", "_packs", "_identities"];

        var touching = CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
            .OfType<MethodDeclarationSyntax>()
            .Where(method => method.Modifiers.Any(SyntaxKind.PublicKeyword)
                             && !method.Identifier.Text.StartsWith("Add")
                             && !method.Identifier.Text.StartsWith("Build"))
            .Where(method => method.DescendantNodes().OfType<IdentifierNameSyntax>()
                .Any(name => catalogueFields.Contains(name.Identifier.Text)))
            .Select(method => method.Identifier.Text);

        Assert.That(touching, Is.Empty);
    }

    /// <summary>Every extension on the builder in the repo keeps the rule.</summary>
    [Test]
    public void EveryExtensionInTheRepo_KeepsTheNameRule()
    {
        var broken = Roots.SelectMany(ProjectSources.Of)
            .Where(file => !file.Path.Contains("/tests/") && file.Text.Contains("this LouisAgentBuilder"))
            .SelectMany(file => Breaches(file.Text).Select(name => $"{file.Path}: {name}"));

        Assert.That(broken, Is.Empty);
    }

    /// <summary>
    /// The rule catches both ways of breaking it, on planted source: an <c>Add…</c> part of the host, and a bare
    /// method that adds to the catalogue. A method that keeps it passes.
    /// </summary>
    [TestCase("public static LouisAgentBuilder AddAnthropic(this LouisAgentBuilder a) => a.Provider(p);",
        "AddAnthropic")]
    [TestCase("public static LouisAgentBuilder Puls(this LouisAgentBuilder a) => a.AddPack<P>();", "Puls")]
    [TestCase("public static LouisAgentBuilder Anthropic(this LouisAgentBuilder a) => a.Provider(p);", null)]
    [TestCase("public static LouisAgentBuilder AddPuls(this LouisAgentBuilder a) => a.AddPack<P>().AddIdentity<I>();",
        null)]
    [TestCase("public static LouisAgentBuilder Api(this LouisAgentBuilder a) { a.Services.AddApi(); return a; }", null)]
    [TestCase("public static LouisAgentBuilder AddApi(this LouisAgentBuilder a) { a.Services.AddApi(); return a; }",
        "AddApi")]
    public void TheRule_CatchesEachBreach(string method, string? breach)
    {
        var found = Breaches($"static class Parts {{ {method} }}");

        Assert.That(found, breach is null ? Is.Empty : Is.EqualTo(new[] { breach }));
    }

    /// <summary>
    /// The extensions on the builder in some source whose name says the opposite of what they do: an <c>Add…</c> one
    /// that adds nothing to the catalogue, or a bare one that does.
    /// </summary>
    private static IEnumerable<string> Breaches(string source) =>
        CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Where(ExtendsTheBuilder)
            .Where(method => method.Identifier.Text.StartsWith("Add") != AddsToTheCatalogue(method))
            .Select(method => method.Identifier.Text);

    /// <summary>Whether a method is an extension on the builder.</summary>
    private static bool ExtendsTheBuilder(MethodDeclarationSyntax method) =>
        method.ParameterList.Parameters.FirstOrDefault() is { } first
        && first.Modifiers.Any(SyntaxKind.ThisKeyword)
        && first.Type?.ToString().Split('.')[^1] == nameof(LouisAgentBuilder);

    /// <summary>
    /// Whether a method adds to the catalogue: it calls one of the builder's catalogue members, or an <c>Add…</c>
    /// method on the builder it was given, as an agent's method calls another's. A call on anything else, such as
    /// <c>services.AddSingleton</c>, adds nothing to the catalogue.
    /// </summary>
    private static bool AddsToTheCatalogue(MethodDeclarationSyntax method)
    {
        string builder = method.ParameterList.Parameters[0].Identifier.Text;
        return method.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Select(call => call.Expression)
            .OfType<MemberAccessExpressionSyntax>()
            .Any(access => CatalogueMembers.Contains(access.Name.Identifier.Text)
                           || (access.Name.Identifier.Text.StartsWith("Add") && StartsAt(access, builder)));
    }

    /// <summary>
    /// Whether a chain of calls starts at the named parameter, the builder the method was given. A chain that goes
    /// through the builder's <c>Services</c> registers on the host's container, never in the catalogue (Louis's pick,
    /// 2026-11-30: a library adds its part through <c>Services</c>), so it doesn't count.
    /// </summary>
    private static bool StartsAt(ExpressionSyntax expression, string parameter) => expression switch
    {
        IdentifierNameSyntax name => name.Identifier.Text == parameter,
        MemberAccessExpressionSyntax { Name.Identifier.Text: nameof(LouisAgentBuilder.Services) } => false,
        MemberAccessExpressionSyntax access => StartsAt(access.Expression, parameter),
        InvocationExpressionSyntax call => StartsAt(call.Expression, parameter),
        _ => false
    };
}
