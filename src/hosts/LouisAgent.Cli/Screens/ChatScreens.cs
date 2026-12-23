using LouisAgent.Cli.Screens.Plain;
using LouisAgent.Cli.Screens.Rich;

namespace LouisAgent.Cli.Screens;

/// <summary>Picks the one screen a run is shown on.</summary>
internal static class ChatScreens
{
    /// <summary>
    /// The rich screen where it fits, and else the plain one. Whoever opens it closes it, which puts the terminal back.
    /// </summary>
    public static IChatScreen Open(TerminalFacts facts) =>
        facts.FitsRichChat ? OpenRich(facts.TakesEncoding) : new PlainScreen();

    /// <summary>The rich screen, on a terminal made ready for it.</summary>
    private static RichScreen OpenRich(bool takesEncoding)
    {
        // The settings come first: the console's writer keeps the encoding it was made with.
        var terminal = TerminalSettings.Open(takesEncoding);
        return new RichScreen(new RichConsole(Console.Out), terminal);
    }
}
