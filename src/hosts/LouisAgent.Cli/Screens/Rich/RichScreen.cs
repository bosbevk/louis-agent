using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Messages.Holes.Screen;
using LouisAgent.Cli.Screens.Plain;
using LouisAgent.Cli.Text;
using Spectre.Console;

namespace LouisAgent.Cli.Screens.Rich;

/// <summary>
/// The chat in colour, for a person at a terminal. Every colour is the chat's own word about something, so a question
/// and what the person types have none.
/// </summary>
/// <param name="console">The one way out to the terminal.</param>
/// <param name="terminal">Puts back what was set on the terminal for this screen; a test may have nothing set.</param>
internal sealed class RichScreen(RichConsole console, IDisposable? terminal = null) : IChatScreen
{
    /// <summary>
    /// Held while the screen closes, so when the end of the chat and Ctrl+C come together, neither lets the program end
    /// before the terminal is put back.
    /// </summary>
    private readonly Lock _closing = new();

    /// <summary>The terminal has been given back.</summary>
    private bool _isClosed;

    /// <inheritdoc/>
    public void ShowWelcome(string? opening)
    {
        WriteLine(MessageText.Format(CliUserText.Banner), ScreenColours.Plain);
        WriteLine(MessageText.Format(CliUserText.BannerHelp), ScreenColours.Plain);
        WriteLine(MessageText.Format(CliUserText.BannerCommands), ScreenColours.Plain);
        ShowPromptOpening(opening);
    }

    /// <inheritdoc/>
    public void ShowPromptOpening(string? opening)
    {
        using var written = new StringWriter();
        PlainOpening.Write(written, opening);
        console.Write(written.ToString(), ScreenColours.Plain);
    }

    /// <inheritdoc/>
    public void AskForMessage()
    {
        console.Write(MessageText.Format(CliUserText.YouPrompt), ScreenColours.Accent);
        // What the person types is echoed in whatever colour is on, so none is.
        console.Write("", ScreenColours.Plain);
    }

    /// <inheritdoc/>
    public void StartReply() => console.Write(MessageText.Format(CliUserText.AssistantRow), ScreenColours.Accent);

    /// <inheritdoc/>
    public void EndReply() => WriteLine("\n", ScreenColours.Plain);

    /// <inheritdoc/>
    public void ShowThinking(string text) => console.Write(text, ScreenColours.Quiet);

    /// <inheritdoc/>
    public void ShowAnswer(string text) => console.Write(text, ScreenColours.Plain);

    /// <inheritdoc/>
    public void BreakLine() => WriteLine("", ScreenColours.Plain);

    /// <inheritdoc/>
    public void ShowCall(ToolCallStatusHoles call) =>
        WriteLine(StatusLine.Of(MessageText.Format(CliUserText.ToolCallStatus, call)), ScreenColours.Quiet);

    /// <inheritdoc/>
    public void ShowResult(ToolOutcome outcome, ToolResultStatusHoles result) =>
        ShowResult(outcome, result.Outcome, MessageText.Format(CliUserText.ToolResultStatus, result));

    /// <inheritdoc/>
    public void ShowResult(ToolOutcome outcome, NamedToolResultStatusHoles result) =>
        ShowResult(outcome, result.Outcome, MessageText.Format(CliUserText.NamedToolResultStatus, result));

    /// <inheritdoc/>
    public void ShowQuestion(AskToRunHoles call) =>
        console.Write(MessageText.Format(CliUserText.AskToRun, call), ScreenColours.Plain);

    /// <inheritdoc/>
    public void ShowNotice(ChatNotice kind, string text) =>
        // A command's reply stands apart, between blank lines; the chat's other words bring their own.
        WriteLine(kind is ChatNotice.CommandReply ? $"\n{text}\n" : text, ColourOf(kind));

    /// <inheritdoc/>
    public void ShowUsage(string line) => WriteLine($"{line}{Environment.NewLine}", ScreenColours.Quiet);

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_closing)
        {
            if (_isClosed) return;
            _isClosed = true;

            try
            {
                console.Dispose();
            }
            finally
            {
                terminal?.Dispose();
            }
        }
    }

    /// <summary>
    /// Shows a result with only the chat's own word for it in colour. What the tool said stays quiet, so it can't lend
    /// itself the look of a good or a bad end.
    /// </summary>
    private void ShowResult(ToolOutcome outcome, string word, string status)
    {
        string line = StatusLine.Of(status);
        int end = line.IndexOf(word, StringComparison.Ordinal) + word.Length;
        console.Write(line[..end], ColourOf(outcome));
        WriteLine(line[end..], ScreenColours.Quiet);
    }

    /// <summary>Writes the text and ends its line.</summary>
    private void WriteLine(string text, Style style) => console.Write($"{text}{Environment.NewLine}", style);

    /// <summary>The colour of an outcome's word. A tool that failed politely is done too, so done isn't green.</summary>
    private static Style ColourOf(ToolOutcome outcome) => outcome switch
    {
        ToolOutcome.Done => ScreenColours.Accent,
        ToolOutcome.Failed => ScreenColours.Bad,
        ToolOutcome.Refused or ToolOutcome.NotRun or ToolOutcome.MayHaveRun => ScreenColours.Warning,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null)
    };

    /// <summary>The colour of what the chat itself has to say.</summary>
    private static Style ColourOf(ChatNotice kind) => kind switch
    {
        ChatNotice.CommandReply => ScreenColours.Plain,
        ChatNotice.Stopped => ScreenColours.Warning,
        ChatNotice.Failed => ScreenColours.Bad,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };
}
