namespace LouisAgent.Core.Tests.Docs.Catalogue;

/// <summary>
/// One guard on the catalogue's safety page: its id, its status, and what its <i>Held by</i> cell says, the tests
/// that hold it, <c>gap</c> or <c>planned</c>, and where in the code it lives.
/// </summary>
internal sealed record SafetyGuard(string Id, string Feature, string Status, string HeldBy, string WhereItLives)
{
    /// <summary>What a guard no test holds yet says in its <i>Held by</i> cell.</summary>
    public const string Gap = "gap";

    /// <summary>What a guard not built yet says in its <i>Held by</i> cell.</summary>
    public const string Planned = "planned";

    /// <summary>The safety page, as it is on disk now.</summary>
    public static readonly string PagePath = Path.Combine(TestPaths.RepoRoot, "src/docs/catalogue/safety.md");

    /// <summary>A guard that isn't built yet.</summary>
    public bool IsPlanned => Status.StartsWith("Planned", StringComparison.Ordinal);

    /// <summary>The tests the cell names, each <c>Class.Method</c> in code font, or none.</summary>
    public IReadOnlyList<string> Tests =>
    [
        .. HeldBy.Split('`').Where((_, index) => index % 2 == 1)
    ];

    /// <summary>
    /// The files and folders its <i>Where it lives</i> cell names in code font, each as written: from the repo's
    /// root, from src/engine, or a bare file name. A type or a project's name is no path.
    /// </summary>
    public IReadOnlyList<string> Paths =>
    [
        .. WhereItLives.Split('`').Where((_, index) => index % 2 == 1).Where(IsPath)
    ];

    /// <summary>Whether a code span names a file or a folder, not a type, a member or a project.</summary>
    private static bool IsPath(string span)
    {
        // A file's extension is lower case, as .cs; the part after a dot in a member's or a project's name, as .Api,
        // starts upper case.
        string extension = Path.GetExtension(span);
        return span.Contains('/') ||
               (extension.Length > 1 && extension[1..].All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c)));
    }

    /// <summary>
    /// Every row of every table on a page, read by its header's names, so a table that lacks a column gives that
    /// cell as empty.
    /// </summary>
    public static IReadOnlyList<SafetyGuard> Parse(string page)
    {
        List<SafetyGuard> guards = [];
        string[]? header = null;
        foreach (string line in page.ReplaceLineEndings("\n").Split('\n'))
        {
            if (!line.StartsWith('|'))
            {
                header = null;
                continue;
            }

            string[] cells = Cells(line);
            if (header is null)
            {
                header = cells;
                continue;
            }

            if (cells[0].StartsWith("---", StringComparison.Ordinal)) continue;

            guards.Add(new SafetyGuard(Cell(header, cells, "Id"), Cell(header, cells, "Feature"),
                Cell(header, cells, "Status"), Cell(header, cells, "Held by"), Cell(header, cells, "Where it lives")));
        }

        return guards;
    }

    /// <summary>A table line's cells, trimmed, without the empty ones outside the first and last bar.</summary>
    private static string[] Cells(string line) =>
        line.Trim().Trim('|').Split('|').Select(cell => cell.Trim()).ToArray();

    /// <summary>The cell under the named column, or empty when the table has no such column.</summary>
    private static string Cell(string[] header, string[] cells, string column)
    {
        int index = Array.IndexOf(header, column);
        return index >= 0 && index < cells.Length ? cells[index] : "";
    }
}
