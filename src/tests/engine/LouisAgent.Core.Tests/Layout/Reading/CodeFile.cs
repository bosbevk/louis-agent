using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LouisAgent.Core.Tests.Layout.Reading;

/// <summary>
/// A C# file read as a syntax tree: its namespace, its top-level types and what it depends on. A string, a comment
/// or a disabled block is no node of the tree, so what one only says never counts.
/// </summary>
/// <remarks>
/// A Gateway: the one place that knows a C# file is read by Roslyn. The rules ask its <see cref="Dependency"/>
/// records, so a using is the same question whichever of its four forms it takes, and a rule never parses text.
/// </remarks>
/// <param name="Where">The file's path, as a failure names it.</param>
/// <param name="Namespace">The namespace it declares, file-scoped or a block, or none.</param>
/// <param name="TopLevelTypes">The types declared outside any other type, by name.</param>
/// <param name="Dependencies">Every using, in the file's order.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public sealed record CodeFile(
    string Where,
    string? Namespace,
    IReadOnlyList<string> TopLevelTypes,
    IReadOnlyList<Dependency> Dependencies)
{
    /// <summary>Reads a C# file's text.</summary>
    public static CodeFile Parse(string source, string where)
    {
        var tree = CSharpSyntaxTree.ParseText(source);
        var root = tree.GetCompilationUnitRoot();

        var usings = root.DescendantNodes().OfType<UsingDirectiveSyntax>()
            .Where(directive => directive.NamespaceOrType is not null)
            .Select(directive => new Dependency(Plain(directive.NamespaceOrType!), KindOf(directive),
                $"{where}:{LineOf(directive)}"))
            .ToList();
        string? declared = root.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault() is { } block
            ? Plain(block.Name)
            : null;
        var types = root.DescendantNodes().OfType<MemberDeclarationSyntax>()
            .Where(member => member.Parent is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)
            .Select(NameOf)
            .OfType<string>()
            .ToList();
        return new CodeFile(where, declared, types, usings);
    }

    /// <summary>How a using reaches: a global one reaches every file, so it is named first of the four.</summary>
    private static DependencyKind KindOf(UsingDirectiveSyntax directive) => directive switch
    {
        _ when directive.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword) => DependencyKind.GlobalUsing,
        { Alias: not null } => DependencyKind.AliasUsing,
        _ when directive.StaticKeyword.IsKind(SyntaxKind.StaticKeyword) => DependencyKind.StaticUsing,
        _ => DependencyKind.Using,
    };

    /// <summary>A type declaration's name, or none for a member that declares no type.</summary>
    private static string? NameOf(MemberDeclarationSyntax member) => member switch
    {
        BaseTypeDeclarationSyntax type => type.Identifier.Text,
        DelegateDeclarationSyntax type => type.Identifier.Text,
        _ => null,
    };

    /// <summary>A name as one plain string, with no space inside and no <c>global::</c> in front.</summary>
    private static string Plain(SyntaxNode name) =>
        string.Concat(name.ToString().Where(letter => !char.IsWhiteSpace(letter))).Replace("global::", "");

    /// <summary>The line a node starts on, counted from one.</summary>
    private static int LineOf(SyntaxNode node) =>
        node.SyntaxTree.GetLineSpan(node.Span).StartLinePosition.Line + 1;
}
