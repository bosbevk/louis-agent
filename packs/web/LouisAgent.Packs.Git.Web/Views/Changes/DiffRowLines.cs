using LouisAgent.Packs.Git.Web.Changes;
using LouisAgent.Web.Controls.Workspace;

namespace LouisAgent.Packs.Git.Web.Views.Changes;

/// <summary>
/// A diff's rows as the framework's <see cref="DiffLine"/>s, for its <c>DiffLines</c> to draw: the kind the diff
/// reader writes for each row becomes the line's kind.
/// </summary>
public static class DiffRowLines
{
    /// <summary>The rows as lines, in their order.</summary>
    public static List<DiffLine> Of(IEnumerable<DiffRow> rows) =>
        [.. rows.Select(row => new DiffLine(KindOf(row.Kind), row.Old, row.New, row.Text))];

    /// <summary>The line's kind for the reader's name of a row's, one arm a name (ADR 0051).</summary>
    private static DiffLineKind KindOf(string kind) => kind switch
    {
        "add" => DiffLineKind.Added,
        "del" => DiffLineKind.Removed,
        "hunk" => DiffLineKind.Hunk,
        "note" => DiffLineKind.Note,
        _ => DiffLineKind.Kept
    };
}
