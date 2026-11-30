using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LouisAgent.Core.Tests.Layout.Reading;

/// <summary>
/// A C# file as every build could compile it: one syntax tree for each combination of the symbols its
/// <c>#if</c> and <c>#elif</c> lines name, each defined or not. A branch is disabled text in one tree and code in
/// another, so between them every branch is read, one that needs a symbol on and another off too.
/// </summary>
/// <remarks>
/// Roslyn parses with no preprocessor symbols unless it is given some (<c>CSharpParseOptions</c>), so one parse sees
/// only the branches a build with no symbols would. A file with no conditional lines is one parse. The count of
/// trees doubles with each symbol, so a file naming more than <see cref="MostSymbols"/> fails, and says so, rather
/// than pass on branches it never read.
/// </remarks>
public static class CompiledBranches
{
    /// <summary>The most symbols one file's branches may name: 64 parses.</summary>
    public const int MostSymbols = 6;

    /// <summary>Every tree a build of the file could compile, the one with no symbol defined first.</summary>
    public static IReadOnlyList<CompilationUnitSyntax> Of(string source, string where)
    {
        var plain = CSharpSyntaxTree.ParseText(source).GetCompilationUnitRoot();
        var symbols = SymbolsOf(plain);
        if (symbols.Count > MostSymbols)
            throw new InvalidOperationException(
                $"{where} names {symbols.Count} symbols in its #if lines; the reader reads at most {MostSymbols}");

        return
        [
            plain,
            .. EveryCombination(symbols).Skip(1).Select(defined => CSharpSyntaxTree
                .ParseText(source, CSharpParseOptions.Default.WithPreprocessorSymbols(defined))
                .GetCompilationUnitRoot())
        ];
    }

    /// <summary>The symbols a file's <c>#if</c> and <c>#elif</c> lines name, each once, in the file's order.</summary>
    private static IReadOnlyList<string> SymbolsOf(CompilationUnitSyntax root) =>
        root.DescendantTrivia()
            .Select(trivia => trivia.GetStructure())
            .OfType<ConditionalDirectiveTriviaSyntax>()
            .SelectMany(directive => directive.Condition.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
            .Select(symbol => symbol.Identifier.Text)
            .Distinct()
            .ToList();

    /// <summary>
    /// Every set of the symbols, from none to all: bit <c>i</c> of a count says whether symbol <c>i</c> is in.
    /// </summary>
    private static IEnumerable<string[]> EveryCombination(IReadOnlyList<string> symbols) =>
        Enumerable.Range(0, 1 << symbols.Count)
            .Select(set => symbols.Where((_, index) => (set & (1 << index)) != 0).ToArray());
}
