using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.Output;

namespace LouisAgent.Cli.Screens;

/// <summary>
/// What there is to know about the terminal before a screen is picked for it. A fact nobody gives is a no, and with
/// none given the chat is plain.
/// </summary>
internal sealed record TerminalFacts
{
    /// <summary>A chat is about to open, and not a single prompt, whose reply a script may read.</summary>
    public bool IsChat { get; init; }

    /// <summary>The person's lines come from a keyboard, and not from a file or another program.</summary>
    public bool IsInputTerminal { get; init; }

    /// <summary>What is written shows on a terminal, and doesn't go to a file or another program.</summary>
    public bool IsOutputTerminal { get; init; }

    /// <summary>The log shows on a terminal too, and doesn't go to a file or another program.</summary>
    public bool IsErrorTerminal { get; init; }

    /// <summary>The terminal shows colour.</summary>
    public bool ShowsColour { get; init; }

    /// <summary>The terminal shows any colour in 24 bits, not only the sixteen it has shades of its own for.</summary>
    public bool ShowsTrueColour { get; init; }

    /// <summary>The person asked every program for no colour.</summary>
    public bool IsColourRefused { get; init; }

    /// <summary>
    /// The terminal reads what is written in the encoding .NET sets, as a Windows console does. Anywhere else .NET can
    /// change only what it writes itself, and the terminal would show the wrong letters.
    /// </summary>
    public bool TakesEncoding { get; init; }

    /// <summary>The rich chat fits here: someone sits at a terminal with colour, and wants it.</summary>
    public bool FitsRichChat => IsChat && IsInputTerminal && IsOutputTerminal && ShowsColour && !IsColourRefused;

    /// <summary>Asks the console, and leaves it as it was.</summary>
    /// <param name="isChat">A chat is about to open, and not a single prompt.</param>
    public static TerminalFacts Read(bool isChat)
    {
        // Asking about colour can change the console's mode, and the plain screen is owed the one there was.
        using var mode = ConsoleMode.Keep();
        return new TerminalFacts
        {
            IsChat = isChat,
            IsInputTerminal = !Console.IsInputRedirected,
            IsOutputTerminal = !Console.IsOutputRedirected,
            IsErrorTerminal = !Console.IsErrorRedirected,
            ShowsColour = TerminalOutput.FindsColour(Console.Out),
            ShowsTrueColour = TerminalOutput.FindsTrueColour(Console.Out),
            IsColourRefused = AsksForNoColour(),
            TakesEncoding = OperatingSystem.IsWindows()
        };
    }

    /// <summary>The setting many programs obey says no colour; set to nothing, it says nothing.</summary>
    /// <seealso href="https://no-color.org/">NO_COLOR</seealso>
    public static bool AsksForNoColour() => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NO_COLOR"));
}
