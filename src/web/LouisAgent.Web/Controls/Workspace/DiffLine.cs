namespace LouisAgent.Web.Controls.Workspace;

/// <summary>
/// One line of a <see cref="DiffLines"/>: what it is, its number in the old file and in the new, either empty
/// where it has none, and its text.
/// </summary>
public sealed record DiffLine(DiffLineKind Kind, string Old, string New, string Text);
