using LouisAgent.Cli.Text;

namespace LouisAgent.Cli.Lines;

/// <summary>A message that waits for a place on the screen.</summary>
/// <param name="Order">When it came, as a number that only goes up.</param>
/// <param name="Text">What it says.</param>
/// <param name="Line">The program's line it is; none for a message of the log.</param>
internal sealed record HeldMessage(long Order, string Text, ChatLine? Line = null)
{
    /// <summary>What the chat writes before it: the mark of a program's line, and nothing before any other.</summary>
    public string Mark => Line is null ? string.Empty : LineMark.Start;

    /// <summary>
    /// How many characters it takes of the room there is, the mark not counted. An empty one takes one too, or there
    /// would be no end to them.
    /// </summary>
    public int Room => Math.Max(1, Text.Length);
}
