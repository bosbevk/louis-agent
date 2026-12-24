namespace LouisAgent.Cli.Text;

/// <summary>
/// What stands before a program's line. The chat puts it there and starts no row of its own with it, so whatever a line
/// says, a person can tell it from the chat's words.
/// </summary>
internal static class LineMark
{
    /// <summary>The mark, with the space after it.</summary>
    public const string Start = "* ";
}
