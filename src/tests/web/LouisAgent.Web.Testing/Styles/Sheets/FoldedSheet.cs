using LouisAgent.Testing;

namespace LouisAgent.Web.Testing.Styles.Sheets;

/// <summary>
/// A Sass sheet read as one line, so a test can look for a declaration with a plain string check whatever the
/// sheet's line ends and indents are.
/// </summary>
/// <remarks>
/// One reader on one type: the tests of the surface tools each wrote the same fold where they stood (ADR 0123), and
/// a plain check on the folded text is what stands in for a regular expression (ADR 0057).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0057-regex-is-the-last-option.md">ADR 0057: a regular expression is the last option</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public static class FoldedSheet
{
    /// <summary>A sheet from the repo's root, every run of spaces and line ends as one space.</summary>
    public static string Read(string path) => string.Join(' ',
        File.ReadAllText(Path.Combine(TestPaths.RepoRoot, path))
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>The body of a mixin in a folded sheet, from its opening up to its first closing brace.</summary>
    public static string Mixin(string sheet, string opening)
    {
        int start = sheet.IndexOf(opening, StringComparison.Ordinal);
        if (start < 0)
            throw new ArgumentException($"The sheet has no {opening}", nameof(opening));

        return sheet[start..sheet.IndexOf('}', start)];
    }
}
