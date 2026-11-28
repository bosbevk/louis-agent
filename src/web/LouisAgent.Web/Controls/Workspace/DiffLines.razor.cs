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

    /// <summary>The file the lines are of, as a heading that stays put over them; none for the lines alone.</summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>A quieter line beside the heading, such as what changed; none for none.</summary>
    [Parameter] public RenderFragment? About { get; set; }

    /// <summary>A file's lines under their heading, set apart by a rule, or the lines alone.</summary>
    private string SectionClass => Title is null ? "diff-lines" : "patch-file";

    /// <summary>A line's class for its kind, one arm a kind (ADR 0051).</summary>
    private static string ClassOf(DiffLineKind kind) => kind switch
    {
        DiffLineKind.Added => "diff-add",
        DiffLineKind.Removed => "diff-del",
        DiffLineKind.Hunk => "diff-hunk",
        DiffLineKind.Note => "diff-note",
        _ => "diff-ctx"
    };
}
