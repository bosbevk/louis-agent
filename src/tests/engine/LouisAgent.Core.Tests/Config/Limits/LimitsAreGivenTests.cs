using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LouisAgent.Core.Tests.Config.Limits;

/// <summary>
/// A part that keeps to a limit is given the limits object, required, and reads it where it needs it: production code
/// never makes a limits object of its own, never takes one that may be left out, and never gives a limits field or
/// property a default. Only a limits type holds defaults, its parts' among them, so the host's bound values are the
/// ones every part keeps to, and a test builds the limits it means.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public class LimitsAreGivenTests
{
    /// <summary>Every folder of our own C#: the framework, its packs and the demos.</summary>
    private static readonly string[] Roots = ["src", "packs", "demos"];

    /// <summary>What the test says when it finds one.</summary>
    private const string Hint = """
        a part that keeps to a limit takes the limits object as a required parameter and reads it where it needs it:
        no `XLimits? limits = null`, no `?? new XLimits()`, no `= new XLimits().Value`, no limits field with a default
        (.claude/rules/csharp.md, Values)
        """;

    /// <summary>No production file makes, defaults or makes optional a limits object.</summary>
    [Test]
    public void NoPart_MakesOrDefaultsItsOwnLimits()
    {
        var found = Roots.SelectMany(ProjectSources.Of)
            .Where(source => !IsATest(source.Path))
            .SelectMany(source => Breaches(source.Text, source.Path))
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.That(found, Is.Empty, $"{Hint}\n{string.Join("\n", found)}");
    }

    /// <summary>
    /// It finds each shape: a limits object made with <c>new</c> or <c>new()</c>, in a property, a field or a
    /// sum; a limits parameter that may be null or has a default; a limits field or property that may be null. It
    /// leaves alone a limits type's own parts, a required parameter, and a field that keeps the limits it was given.
    /// </summary>
    [Test]
    public void TheReader_FindsEachShape_NotALimitsTypesOwnParts()
    {
        const string source = """
            class Part(HostLimits limits, WebLimits? web = null, TurnLimits turns = null)
            {
                int Wait => (web ?? new WebLimits()).Pages;
                EngineLimits All { get; init; } = new();
                int Engines { get; } = new HostLimits().Engines;
                private readonly HostLimits _host = new();
                private readonly DelegationLimits? _delegation;
                WebLimits? Web { get; init; }
                private readonly HostLimits _given = limits;
            }
            class EngineLimits
            {
                public TurnLimits Turns { get; set; } = new();
                public HostLimits Host { get; set; } = new HostLimits();
            }
            """;
        string[] expected = ["Sample.cs:1", "Sample.cs:1", "Sample.cs:3", "Sample.cs:4", "Sample.cs:5", "Sample.cs:6",
            "Sample.cs:7", "Sample.cs:8"];

        Assert.That(Breaches(source, "Sample.cs"), Is.EqualTo(expected));
    }

    /// <summary>Whether a file is a test's or a test helper's, which builds the limits it means.</summary>
    private static bool IsATest(string path) =>
        path.Contains("/tests/") || path.Contains(".Tests/") || path.Contains(".Testing/")
        || path.Contains(".IntegrationTests/");

    /// <summary>Each place in the file that makes, defaults or makes optional a limits object.</summary>
    private static IEnumerable<string> Breaches(string source, string where) =>
        CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
            .Where(node => Makes(node) || LeavesOut(node))
            .Where(node => !InALimitsType(node))
            .Select(node => node.GetLocation().GetLineSpan().StartLinePosition.Line + 1)
            .Order()
            .Select(line => $"{where}:{line}");

    /// <summary>
    /// Whether the node makes a limits object: <c>new XLimits()</c> anywhere, or <c>new()</c> given to a limits
    /// property, field or local. A parameter's <c>new()</c> is its default, which <see cref="LeavesOut"/> finds.
    /// </summary>
    private static bool Makes(SyntaxNode node) => node switch
    {
        ObjectCreationExpressionSyntax created => IsLimits(created.Type),
        ImplicitObjectCreationExpressionSyntax implied => IsLimits(DeclaredTypeOf(implied)),
        _ => false
    };

    /// <summary>
    /// Whether the node lets a limits object be left out: a limits parameter that may be null or has a default, or a
    /// limits field or property that may be null.
    /// </summary>
    private static bool LeavesOut(SyntaxNode node) => node switch
    {
        ParameterSyntax { Type: { } type } parameter => IsLimits(type)
                                                       && (type is NullableTypeSyntax || parameter.Default is not null),
        PropertyDeclarationSyntax property => IsLimits(property.Type) && property.Type is NullableTypeSyntax,
        FieldDeclarationSyntax field => IsLimits(field.Declaration.Type)
                                        && field.Declaration.Type is NullableTypeSyntax,
        _ => false
    };

    /// <summary>The type a <c>new()</c> takes from where it is given: a property's, a field's or a local's.</summary>
    private static TypeSyntax? DeclaredTypeOf(ImplicitObjectCreationExpressionSyntax implied) =>
        implied.Parent?.Parent switch
        {
            PropertyDeclarationSyntax property => property.Type,
            VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } => declaration.Type,
            _ => null
        };

    /// <summary>Whether a type is a limits type, or one that may be null: its name ends in <c>Limits</c>.</summary>
    private static bool IsLimits(TypeSyntax? type) =>
        (type is NullableTypeSyntax nullable ? nullable.ElementType : type)?.ToString().Split('.').Last()
        .EndsWith("Limits", StringComparison.Ordinal) ?? false;

    /// <summary>Whether the node sits in a limits type, which holds its own defaults and its parts'.</summary>
    private static bool InALimitsType(SyntaxNode node) =>
        node.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault() is { } type
        && type.Identifier.Text.EndsWith("Limits", StringComparison.Ordinal);
}
