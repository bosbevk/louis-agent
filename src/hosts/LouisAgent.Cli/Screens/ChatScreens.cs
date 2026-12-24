using LouisAgent.Cli.Lines;
using LouisAgent.Cli.Screens.Plain;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.Live;
using LouisAgent.Cli.Screens.Rich.Typing;

namespace LouisAgent.Cli.Screens;

/// <summary>Picks the one screen a run is shown on.</summary>
internal static class ChatScreens
{
    /// <summary>
    /// The rich screen where it fits, and else the plain one. Whoever opens it closes it, which puts the terminal back.
    /// </summary>
    /// <param name="facts">What there is to know about the terminal.</param>
    /// <param name="keyboard">
    /// Where the rich screen gets what a person types, key by key; none in a program that didn't ask for that.
    /// </param>
    /// <param name="lines">Has lines of the program's to show; none in a program that didn't ask for that.</param>
    public static IChatScreen Open(TerminalFacts facts, KeyboardLines? keyboard = null, ChatLines? lines = null) =>
        facts.FitsRichChat ? OpenRich(facts, keyboard, lines) : new PlainScreen(lines: lines);

    /// <summary>
    /// The rich screen, on a terminal made ready for it. A log that goes somewhere else is left alone.
    /// </summary>
    private static RichScreen OpenRich(TerminalFacts facts, KeyboardLines? keyboard, ChatLines? lines)
    {
        // A writer of the console's keeps the encoding it was made with. So stderr is taken before the settings, to go
        // back into the terminal as it was, and the way to the screen after them.
        var errors = facts.IsErrorTerminal ? Console.Error : null;
        var terminal = TerminalSettings.Open(facts.TakesEncoding);
        var console = new RichConsole(Console.Out, showsTrueColour: facts.ShowsTrueColour);
        var log = errors is null ? null : ScreenLog.Open(console, errors);
        var typing = keyboard?.Open(console, TimeProvider.System);
        return new RichScreen(console, TimeProvider.System, terminal, keys: null, log, typing, lines);
    }
}
