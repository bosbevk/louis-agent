namespace LouisAgent.Cli.Lines;

/// <summary>A message that waits for a place on the screen.</summary>
/// <param name="Order">When it came, as a number that only goes up.</param>
/// <param name="Text">What it says.</param>
/// <param name="Line">The program's line it is; none for a message of the log.</param>
internal sealed record HeldMessage(long Order, string Text, ChatLine? Line = null)
{
    /// <summary>
    /// How many characters it takes of the room there is. An empty one takes one too, or there would be no end to them.
    /// </summary>
    public int Room => Math.Max(1, Text.Length);
}
