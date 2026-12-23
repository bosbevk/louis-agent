using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Looks;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Messages.Holes.Screen;
using LouisAgent.Cli.Screens.Plain;
using LouisAgent.Cli.Screens.Rich.Boxes;
using LouisAgent.Cli.Screens.Rich.Live;
using LouisAgent.Cli.Text;
using Spectre.Console;

namespace LouisAgent.Cli.Screens.Rich;

/// <summary>
/// The chat in colour, for a person at a terminal. Every colour is the chat's own word about something, so a call it
/// asks about and what the person types have none.
/// </summary>
/// <param name="console">The one way out to the terminal.</param>
/// <param name="terminal">Puts back what was set on the terminal for this screen; a test may have nothing set.</param>
/// <param name="keys">What was typed before a question: at the keyboard, unless a test hands its own.</param>
internal sealed class RichScreen(RichConsole console, IDisposable? terminal = null, EarlyKeys? keys = null)
    : IChatScreen
{
    /// <summary>
    /// What a row that a status goes on in starts with. No line of the chat's own begins this far in, which is how a
    /// person tells the two apart.
    /// </summary>
    private const string FurtherIn = "      ";

    /// <summary>
    /// Held while the screen closes, so when the end of the chat and Ctrl+C come together, neither lets the program end
    /// before the terminal is put back.
    /// </summary>
    private readonly Lock _closing = new();

    /// <summary>What a person typed before they could read a question.</summary>
    private readonly EarlyKeys _keys = keys ?? EarlyKeys.OfKeyboard();

    /// <summary>The terminal has been given back.</summary>
    private bool _isClosed;

    /// <summary>The name that stands above what the model says now; none until its next first word.</summary>
    private CliUserText? _name;

    /// <summary>The model has thought in this reply, so its answer needs a name too.</summary>
    private bool _hasThought;

    /// <summary>How many line breaks the screen ends on: none in the middle of a row, two under a blank one.</summary>
    private int _breaks = 1;

    /// <inheritdoc/>
    public void ShowWelcome(CliLook look, string? opening)
    {
        console.Draw(WelcomeCard.DrawName(look.Name));
        WriteLine(MessageText.Format(CliUserText.BannerHelp), ScreenColours.Plain);
        // The commands bring the blank line after them, and the table goes above it.
        WriteLine(MessageText.Format(CliUserText.BannerCommands).TrimEnd('\n'), ScreenColours.Plain);
        if (look.Status.Count > 0) console.Draw(WelcomeCard.DrawStatus(look.Status));
        BreakLine();
        ShowPromptOpening(opening);
    }

    /// <inheritdoc/>
    public void ShowPromptOpening(string? opening)
    {
        using var written = new StringWriter();
        PlainOpening.Write(written, opening);
        Write(written.ToString(), ScreenColours.Plain);
    }

    /// <inheritdoc/>
    public void AskForMessage()
    {
        Write(MessageText.Format(CliUserText.YouPrompt), ScreenColours.Accent);
        // What the person types is echoed in whatever colour is on, so none is.
        Write("", ScreenColours.Plain);
    }

    /// <inheritdoc/>
    public void StartReply()
    {
        // The reply before may have been cut off anywhere.
        _name = null;
        _hasThought = false;
        Write(MessageText.Format(CliUserText.AssistantRow), ScreenColours.Accent);
    }

    /// <inheritdoc/>
    public void EndReply() => WriteLine("\n", ScreenColours.Plain);

    /// <inheritdoc/>
    public void ShowThinking(string text) => ShowUnder(CliUserText.ThinkingRow, text, ScreenColours.Quiet);

    /// <inheritdoc/>
    public void ShowAnswer(string text)
    {
        // With no thinking there is nothing to tell the answer from, so it needs no name.
        if (_hasThought) ShowUnder(CliUserText.AnswerRow, text, ScreenColours.Plain);
        else Write(text, ScreenColours.Plain);
    }

    /// <inheritdoc/>
    public void BreakLine() => WriteLine("", ScreenColours.Plain);

    /// <inheritdoc/>
    public void ShowCall(ToolCallStatusHoles call) =>
        ShowStatus(MessageText.Format(CliUserText.ToolCallStatus, call), "", ScreenColours.Quiet);

    /// <inheritdoc/>
    public void ShowResult(ToolOutcome outcome, ToolResultStatusHoles result) =>
        ShowStatus(MessageText.Format(CliUserText.ToolResultStatus, result), result.Outcome, ColourOf(outcome));

    /// <inheritdoc/>
    public void ShowResult(ToolOutcome outcome, NamedToolResultStatusHoles result) =>
        ShowStatus(MessageText.Format(CliUserText.NamedToolResultStatus, result), result.Outcome, ColourOf(outcome));

    /// <inheritdoc/>
    public void ShowQuestion(AskToRunHoles call)
    {
        _name = null;
        console.Draw(QuestionBox.DrawCall(call));
        Write(QuestionBox.OfferAnswers(call.Name, console.Width), ScreenColours.Plain);
        // The person's own Enter ends the row.
        _breaks = 1;
        // Only now is there anything to answer, and the next thing that happens is the reading of their line.
        _keys.ThrowAway();
    }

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
    /// Shows a piece of the model's text under the name of what it is. The name stands right above the first word, with
    /// one blank line over it at the most.
    /// </summary>
    private void ShowUnder(CliUserText name, string text, Style style)
    {
        if (_name == name)
        {
            Write(text, style);
            return;
        }

        // The blank lines before the first word go above the name, as one. What the first line starts with stays.
        int blank = text.Length - text.TrimStart(' ', '\t', '\r', '\n').Length;
        int start = text[..blank].LastIndexOf('\n') + 1;
        while (start > 0 && _breaks < 2) BreakLine();
        if (blank == text.Length) return;

        if (_breaks == 0) BreakLine();
        Write(MessageText.Format(name), ScreenColours.Accent);
        _name = name;
        _hasThought |= name is CliUserText.ThinkingRow;
        Write(text[start..], style);
    }

    /// <summary>
    /// Shows a tool's status with only the chat's own word in it in colour. What the tool said stays quiet and off the
    /// start of a row, so it can't pass for a line of the chat's or lend itself the look of a good or a bad end.
    /// </summary>
    private void ShowStatus(string status, string word, Style style)
    {
        _name = null;
        // Cut here and not by the terminal, and measured with nothing hidden, so every row starts where we say.
        string line = VisibleText.Escape(StatusLine.Of(status));
        string first = CellRows.Cut(line, console.Width)[0];
        int end = Math.Min(line.IndexOf(word, StringComparison.Ordinal) + word.Length, first.Length);

        Write(first[..end], style);
        Write(first[end..], ScreenColours.Quiet);
        if (first.Length < line.Length)
            foreach (string row in CellRows.Cut(line[first.Length..], console.Width - FurtherIn.Length))
                Write($"{Environment.NewLine}{FurtherIn}{row}", ScreenColours.Quiet);
        BreakLine();
    }

    /// <summary>Writes the text and ends its line.</summary>
    private void WriteLine(string text, Style style) => Write($"{text}{Environment.NewLine}", style);

    /// <summary>Writes the text, and keeps count of the line breaks it leaves the screen on.</summary>
    private void Write(string text, Style style)
    {
        console.Write(text, style);

        int end = text.TrimEnd('\r', '\n').Length;
        int breaks = text.AsSpan(end).Count('\n');
        _breaks = end == 0 ? _breaks + breaks : breaks;
    }

    /// <summary>The colour of an outcome's word. A tool that failed politely is done too, so it isn't green.</summary>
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
