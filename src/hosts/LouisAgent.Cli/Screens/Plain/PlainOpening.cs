using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Cli.Screens.Plain;

/// <summary>What a program says before the first question, as plain text.</summary>
internal static class PlainOpening
{
    /// <summary>
    /// Writes the opening with a blank line after it, or nothing when it is blank. It may hold a value read from
    /// elsewhere, so nothing in it is hidden.
    /// </summary>
    public static void Write(TextWriter writer, string? opening)
    {
        if (string.IsNullOrWhiteSpace(opening)) return;
        foreach (string line in VisibleText.EscapeLines(opening.TrimEnd())) writer.WriteLine(line);
        writer.WriteLine();
    }
}
