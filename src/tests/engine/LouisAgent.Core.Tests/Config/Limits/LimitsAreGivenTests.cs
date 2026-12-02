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

    /// <summary>
    /// It finds a limit copied out of the limits object into a field or a property of the part's own, by its
    /// initializer or in a constructor, so a part never keeps a second copy of a value. It leaves alone a limit read
    /// where it is needed, a part of the limits kept as a limits object of its own, and a limit handed to the
    /// collaborator that keeps to it.
    /// </summary>
    [Test]
    public void TheReader_FindsALimitCopiedOut_NotOneReadWhereItIsNeeded()
    {
        const string source = """
            class Session(ApiLimits limits)
            {
                private readonly int _attachmentCharacters = limits.AttachmentCharacters;
                public int AttachmentCharacters { get; init; } = limits.AttachmentCharacters;
                private readonly WebLimits _web = limits.Web;
                int Reads => limits.AttachmentCharacters;
                private readonly CallSlots _slots = new(limits.AttachmentCharacters);
            }
            class Old
            {
                private readonly HostLimits _host;
                private readonly int _most;
                public Old(HostLimits host)
                {
                    _host = host;
                    _most = host.Engines;
                }
            }
            """;
        string[] expected = ["Sample.cs:3", "Sample.cs:4", "Sample.cs:16"];

        Assert.That(Breaches(source, "Sample.cs"), Is.EqualTo(expected));
    }

    /// <summary>Whether a file is a test's or a test helper's, which builds the limits it means.</summary>
    private static bool IsATest(string path) =>
        path.Contains("/tests/") || path.Contains(".Tests/") || path.Contains(".Testing/")
        || path.Contains(".IntegrationTests/");

    /// <summary>Each place in the file that makes, defaults or makes optional a limits object.</summary>
    private static IEnumerable<string> Breaches(string source, string where) =>
        CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
            .Where(node => Makes(node) || LeavesOut(node) || CopiesOut(node))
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

    /// <summary>
    /// Whether the node copies a limit out of a limits object into a field or a property that isn't a limits object:
    /// by the field's or the property's initializer, or by an assignment to a field in a constructor.
    /// </summary>
    private static bool CopiesOut(SyntaxNode node) => node switch
    {
        VariableDeclaratorSyntax { Initializer: { } given, Parent: VariableDeclarationSyntax declaration }
            when declaration.Parent is FieldDeclarationSyntax =>
            !IsLimits(declaration.Type) && ReadsLimits(given.Value, node),
        PropertyDeclarationSyntax { Initializer: { } given } property =>
            !IsLimits(property.Type) && ReadsLimits(given.Value, node),
        AssignmentExpressionSyntax { Left: IdentifierNameSyntax target } assigned
            when node.Ancestors().OfType<ConstructorDeclarationSyntax>().Any() =>
            FieldTypeOf(target.Identifier.Text, node) is { } type && !IsLimits(type)
                                                                 && ReadsLimits(assigned.Right, node),
        _ => false
    };

    /// <summary>
    /// Whether the value reads a member of one of the type's limits objects for itself, at any depth: a read handed
    /// to a collaborator's constructor is that collaborator's to keep to.
    /// </summary>
    private static bool ReadsLimits(ExpressionSyntax value, SyntaxNode where)
    {
        var limits = LimitsNamesIn(where);
        return value.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>()
            .Where(read => !read.Ancestors().TakeWhile(above => above != value.Parent)
                .Any(above => above is BaseObjectCreationExpressionSyntax))
            .Any(read => Leftmost(read) is IdentifierNameSyntax name && limits.Contains(name.Identifier.Text));
    }

    /// <summary>
    /// The names in the node's type that hold a limits object: its parameters, a primary constructor's among them,
    /// and its limits fields and properties.
    /// </summary>
    private static HashSet<string> LimitsNamesIn(SyntaxNode where)
    {
        if (where.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault() is not { } type) return [];
        var parameters = type.DescendantNodes().OfType<ParameterSyntax>()
            .Where(parameter => IsLimits(parameter.Type)).Select(parameter => parameter.Identifier.Text);
        var fields = type.Members.OfType<FieldDeclarationSyntax>().Where(field => IsLimits(field.Declaration.Type))
            .SelectMany(field => field.Declaration.Variables.Select(variable => variable.Identifier.Text));
        var properties = type.Members.OfType<PropertyDeclarationSyntax>().Where(property => IsLimits(property.Type))
            .Select(property => property.Identifier.Text);
        return [.. parameters.Concat(fields).Concat(properties)];
    }

    /// <summary>The start of a chain of member reads: <c>limits</c> in <c>limits.Web.PageBytes</c>.</summary>
    private static ExpressionSyntax Leftmost(MemberAccessExpressionSyntax read) =>
        read.Expression is MemberAccessExpressionSyntax inner ? Leftmost(inner) : read.Expression;

    /// <summary>The declared type of the node's type's field of that name, or none when it has no such field.</summary>
    private static TypeSyntax? FieldTypeOf(string name, SyntaxNode where) =>
        where.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault()?.Members.OfType<FieldDeclarationSyntax>()
            .FirstOrDefault(field => field.Declaration.Variables.Any(variable => variable.Identifier.Text == name))
            ?.Declaration.Type;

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
