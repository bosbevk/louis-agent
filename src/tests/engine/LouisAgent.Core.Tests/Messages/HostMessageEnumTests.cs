using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LouisAgent.Core.Tests.Messages;

/// <summary>
/// Checks the message enums the hosts, sites, tools and packs keep outside core: every member has a [Description]
/// template, and its braces are well-formed named holes. It reads their source with Roslyn because Core.Tests
/// references none of those projects; MessageTemplates holds the same rules for a project that can.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
public partial class HostMessageEnumTests
{
    /// <summary>
    /// The .cs files of every Messages/ folder in the hosts, sites, evals, tools, demos and packs, outside bin and
    /// obj. A root that isn't there fails the test.
    /// </summary>
    private static IEnumerable<string> ListHostMessageFiles() =>
        new[] { "src/hosts", "src/web", "src/site", "src/evals", "src/tools", "demos", "packs/tools", "packs/web" }
            .Select(root => Path.Combine(TestPaths.RepoRoot, root))
            .SelectMany(root => Directory.EnumerateDirectories(root, "Messages", SearchOption.AllDirectories))
            .Where(folder => !folder.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") &&
                             !folder.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.cs"))
            .Order(StringComparer.Ordinal);

    /// <summary>The hosts and tools that have no test project of their own are still in the list.</summary>
    [Test]
    public void TheHostsHaveMessageEnums()
    {
        Assert.That(ListHostMessageFiles().Select(Path.GetFileNameWithoutExtension),
            Is.SupersetOf(new[]
            {
                "AcpLogMessage", "AcpUserText", "AcpModelText", "ApiLogMessage", "McpLogMessage", "CliUserText",
                "OrchestratorToolMessage", "OrchestratorErrorMessage", "OrchestratorLogMessage", "ApiModelText",
                "ApiUserText", "McpText", "ApiErrorMessage", "NowLogMessage", "DocDiagramsUserText",
                "FilmExportUserText", "ProbeUserText"
            }));
    }

    /// <summary>Every member of every message enum has a template, and its braces are only well-formed holes.</summary>
    [Test]
    public void EveryMember_HasATemplate_WithWellFormedHoles()
    {
        var problems = new List<string>();
        foreach (string file in ListHostMessageFiles())
        {
            // Read the file as C#, not line by line: a [Description] split over two lines still counts.
            var enums = CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetRoot()
                .DescendantNodes().OfType<EnumDeclarationSyntax>().ToList();
            if (enums.Count == 0)
            {
                problems.Add($"{file}: no enum");
                continue;
            }

            foreach (EnumMemberDeclarationSyntax member in enums.SelectMany(e => e.Members))
            {
                string name = $"{Path.GetFileNameWithoutExtension(file)}.{member.Identifier.ValueText}";
                if (ReadTemplate(member) is not { } template)
                {
                    problems.Add($"{name} has no [Description]");
                    continue;
                }

                if (Hole().Replace(template, "").IndexOfAny(['{', '}']) >= 0) problems.Add($"{name}: \"{template}\"");
            }
        }

        Assert.That(problems, Is.Empty, string.Join("\n", problems));
    }

    /// <summary>The text of a member's [Description], or null when it has none.</summary>
    private static string? ReadTemplate(EnumMemberDeclarationSyntax member)
    {
        // Take the first argument of the Description attribute; its text is the template.
        var argument = member.AttributeLists.SelectMany(list => list.Attributes)
            .Where(attribute => attribute.Name.ToString() is "Description" or "DescriptionAttribute")
            .Select(attribute => attribute.ArgumentList?.Arguments.FirstOrDefault()?.Expression)
            .FirstOrDefault();
        return argument is null ? null : ReadText(argument);
    }

    /// <summary>
    /// A string written as one literal, or as literals joined with <c>+</c> to keep a line under 120, with its escapes
    /// undone; nothing for anything else.
    /// </summary>
    private static string? ReadText(ExpressionSyntax expression) => expression switch
    {
        LiteralExpressionSyntax literal => literal.Token.ValueText,
        BinaryExpressionSyntax sum when sum.IsKind(SyntaxKind.AddExpression)
                                        && ReadText(sum.Left) is { } left
                                        && ReadText(sum.Right) is { } right => left + right,
        _ => null,
    };

    /// <summary>A named hole in a template: an opening brace, a name, and a closing brace.</summary>
    [GeneratedRegex(@"\{[A-Za-z][A-Za-z0-9]*\}")]
    private static partial Regex Hole();
}
