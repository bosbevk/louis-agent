namespace LouisAgent.Web.Controls.Workspace;

/// <summary>What a line of a diff is: one the change added, one it removed, one it kept around them, or a hunk's
/// header that says where in the file they are.</summary>
public enum DiffLineKind
{
    /// <summary>A line kept, around the change.</summary>
    Kept,

    /// <summary>A line the change added.</summary>
    Added,

    /// <summary>A line the change removed.</summary>
    Removed,

    /// <summary>A hunk's header: where in the file its lines are.</summary>
    Hunk,

    /// <summary>A note in place of lines, such as that a binary file differs.</summary>
    Note
}
