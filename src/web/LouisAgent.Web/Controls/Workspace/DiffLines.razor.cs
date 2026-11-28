using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Workspace;

/// <summary>
/// A diff's lines, each with its old and new numbers and its text, an added one in the theme's colour with a plus,
/// a removed one in the danger colour with a minus; or a quiet line when there is no difference.
/// </summary>
public partial class DiffLines
{
    /// <summary>The lines, in order.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<DiffLine> Lines { get; set; } = [];

    /// <summary>What is said when there is no line; nothing when none is given.</summary>
    [Parameter] public string? Empty { get; set; }

    /// <summary>A line's class for its kind, one arm a kind (ADR 0051).</summary>
    private static string ClassOf(DiffLineKind kind) => kind switch
    {
        DiffLineKind.Added => "diff-add",
        DiffLineKind.Removed => "diff-del",
        DiffLineKind.Hunk => "diff-hunk",
        _ => "diff-ctx"
    };
}
