namespace LouisAgent.Cli.Screens.Plain;

/// <summary>Writes in grey, then puts back the colour there was.</summary>
/// <param name="read">The colour the terminal writes in now.</param>
/// <param name="paint">Changes that colour.</param>
internal sealed class GreyText(Func<ConsoleColor> read, Action<ConsoleColor> paint)
{
    /// <summary>The console's own grey.</summary>
    public static GreyText OfConsole() =>
        new(() => Console.ForegroundColor, colour => Console.ForegroundColor = colour);

    /// <summary>Does the writing in grey.</summary>
    public void Write(Action write)
    {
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
