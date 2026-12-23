namespace LouisAgent.Cli.Screens.Plain;

/// <summary>Writes in grey, then puts back the colour there was.</summary>
/// <param name="read">The colour the terminal writes in now.</param>
/// <param name="paint">Changes that colour.</param>
internal sealed class GreyText(Func<ConsoleColor> read, Action<ConsoleColor> paint)
{
    /// <summary>The person asked for no colour, so the text is written in the colour there is.</summary>
    public bool IsColourRefused { get; init; }

    /// <summary>The console's own grey.</summary>
    public static GreyText OfConsole() =>
        new(() => Console.ForegroundColor, colour => Console.ForegroundColor = colour)
        {
            IsColourRefused = TerminalFacts.AsksForNoColour()
        };

    /// <summary>Does the writing, in grey unless the person wants no colour.</summary>
    public void Write(Action write)
    {
        if (IsColourRefused)
        {
            write();
            return;
        }

        var previous = read();
        paint(ConsoleColor.DarkGray);
        // A write can fail, on a closed pipe for one, and the terminal is owed its colour all the same.
        try
        {
            write();
        }
        finally
        {
            paint(previous);
        }
    }
}
