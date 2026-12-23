using LouisAgent.Cli.Screens;

namespace LouisAgent.Cli.Tests.Terminal;

/// <summary>The terminals the tests open a chat on, by what there is to know about each.</summary>
internal static class Terminals
{
    /// <summary>
    /// A person at a terminal with colour that writes in the encoding it is given, as a Windows console does. The
    /// tests say so themselves, and hold on any machine.
    /// </summary>
    public static TerminalFacts Rich { get; } = new()
    {
        IsChat = true,
        IsInputTerminal = true,
        IsOutputTerminal = true,
        IsErrorTerminal = true,
        ShowsColour = true,
        ShowsTrueColour = true,
        IsColourRefused = false,
        TakesEncoding = true
    };
}
