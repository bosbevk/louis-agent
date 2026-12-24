using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Looks;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Messages.Holes.Screen;
using LouisAgent.Cli.Screens.Plain;
using LouisAgent.Cli.Screens.Rich.Boxes;
using LouisAgent.Cli.Screens.Rich.Live;
using LouisAgent.Cli.Screens.Rich.Typing;
using LouisAgent.Cli.Text;
using Spectre.Console;

namespace LouisAgent.Cli.Screens.Rich;

/// <summary>
/// The chat in colour, for a person at a terminal. Every colour is the chat's own word about something, so a call it
/// asks about and what the person types have none.
/// </summary>
/// <param name="console">The one way out to the terminal.</param>
/// <param name="clock">Times what moves while the person waits.</param>
/// <param name="terminal">Puts back what was set on the terminal for this screen; a test may have nothing set.</param>
/// <param name="keys">What was typed before a question: at the keyboard, unless a test hands its own.</param>
/// <param name="log">Has stderr while this screen is open; none where stderr goes to a file or a program.</param>
/// <param name="typing">
/// What the person types, key by key; none in a program that didn't ask for that, where the terminal shows it.
/// </param>
internal sealed class RichScreen(
    RichConsole console,
    TimeProvider clock,
    IDisposable? terminal = null,
    EarlyKeys? keys = null,
    ScreenLog? log = null,
    ChatTyping? typing = null) : IChatScreen
{
    /// <summary>
    /// Held while the screen closes, so when the end of the chat and Ctrl+C come together, neither lets the program end
    /// before the terminal is put back.
    /// </summary>
    private readonly Lock _closing = new();

    /// <summary>What a person typed before they could read a question.</summary>
    private readonly EarlyKeys _keys = keys ?? Keyboard.FindEarlyKeys();

    /// <summary>The terminal has been given back.</summary>
    private bool _isClosed;

    /// <summary>The last wait that was shown, let go or not; none before the first.</summary>
    private WaitingLine? _waiting;

    /// <summary>The name that stands above what the model says now; none until its next first word.</summary>
    private CliUserText? _name;

    /// <summary>The model has thought in this reply, so its answer needs a name too.</summary>
    private bool _hasThought;

    /// <summary>
    /// The person was asked for a line. It has come when the chat shows something next, except where that says
    /// otherwise.
    /// </summary>
    private bool _isAsking;

    /// <inheritdoc/>
    public void ShowWelcome(CliLook look, string? opening)
    {
        console.DrawBrand(new WelcomeCard(WelcomeWords.Of(look), console.ShowsTrueColour));
        WriteLine(MessageText.Format(CliUserText.BannerHelp), ScreenColours.Plain);
        if (look.Status.Count > 0) console.Draw(StatusTable.Draw(look.Status));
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
        string prompt = MessageText.Format(CliUserText.YouPrompt);
        HoldLog();
        Write(prompt, ScreenColours.Accent);
        // What the person types is echoed in whatever colour is on, so none is.
        Write("", ScreenColours.Plain);
        _isAsking = true;
        typing?.ExpectMessage(prompt, ScreenColours.Accent);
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
    public void EndReply() => WriteBeforeLog("\n", ScreenColours.Plain);

    /// <inheritdoc/>
    public IAsyncDisposable? ShowWaiting(IReadOnlyList<string> running)
    {
        LetLogGo();
        lock (_closing)
        {
            // Started after the screen has closed, nobody would stop it.
            return _isClosed ? null : _waiting = WaitingLine.Start(console, running, clock);
        }
    }

    /// <inheritdoc/>
    public void ShowThinking(string text) => ShowUnder(CliUserText.ThinkingRow, text, ScreenColours.Quiet);

    /// <inheritdoc/>
    public void ShowAnswer(string text)
    {
        // With no thinking there is nothing to tell the answer from, so it needs no name.
        if (_hasThought) ShowUnder(CliUserText.AnswerRow, text, ScreenColours.Plain);
        else WritePiece(text, ScreenColours.Plain);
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
        // Before the box, or a log line could come between it and the line they answer on.
        HoldLog();
        console.Draw(QuestionBox.DrawCall(call));
        string answers = QuestionBox.OfferAnswers(call.Name, console.Width);
        Write(answers, ScreenColours.Plain);
        _isAsking = true;
        // Only now is there anything to answer, and the next thing that happens is the reading of their line.
        if (typing is null) _keys.ThrowAway();
        else typing.ExpectAnswer(answers, ScreenColours.Plain);
    }

    /// <inheritdoc/>
    public void EndRead() => typing?.EndRead();

    /// <inheritdoc/>
    public void ShowNotice(ChatNotice kind, string text)
    {
        // A command's reply stands apart, between blank lines; the chat's other words bring their own.
        if (kind is ChatNotice.CommandReply) WriteLine($"\n{text}\n", ColourOf(kind));
        else WriteBeforeLog(text, ColourOf(kind));
    }

    /// <inheritdoc/>
    public void ShowUsage(string line) => WriteLine($"{line}{Environment.NewLine}", ScreenColours.Quiet);

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_closing)
        {
            if (_isClosed) return;
            _isClosed = true;
            _waiting?.Stop();
            typing?.Dispose();

            try
            {
                log?.Flush();
                console.Dispose();
            }
            finally
            {
                log?.GiveBack();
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
            WritePiece(text, style);
            return;
        }

        LetLogGo();
        // The blank lines before the first word go above the name, as one. What the first line starts with stays.
        int blank = text.Length - text.TrimStart(' ', '\t', '\r', '\n').Length;
        int start = text[..blank].LastIndexOf('\n') + 1;
        while (start > 0 && console.Breaks < RichConsole.BreaksUnderBlankRow) BreakLine();
        if (blank == text.Length) return;

        if (console.Breaks == 0) BreakLine();
        Write(MessageText.Format(name), ScreenColours.Accent);
        _name = name;
        _hasThought |= name is CliUserText.ThinkingRow;
        WritePiece(text[start..], style);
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
        var rows = CellRows.CutFurtherIn(line, console.Width);
        int end = Math.Min(line.IndexOf(word, StringComparison.Ordinal) + word.Length, rows[0].Length);

        Write(rows[0][..end], style);
        Write(rows[0][end..], ScreenColours.Quiet);
        // Each row is left open until the next begins, so no log line comes in between.
        foreach (string row in rows.Skip(1)) Write($"{Environment.NewLine}{row}", ScreenColours.Quiet);
        BreakLine();
    }

    /// <summary>Writes the text and ends its line.</summary>
    private void WriteLine(string text, Style style) => Write($"{text}{Environment.NewLine}", style);

    /// <summary>
    /// Writes a piece of the model's text. A log line that waits comes after the last line break in it, so the row the
    /// piece leaves open doesn't keep it waiting any longer.
    /// </summary>
    private void WritePiece(string text, Style style)
    {
        int start = text.LastIndexOf('\n') + 1;
        Write(text[..start], style);
        Write(text[start..], style);
    }

    /// <summary>Writes the text, after the log that waited for the person's line.</summary>
    private void Write(string text, Style style)
    {
        LetLogGo();
        console.Write(text, style);
    }

    /// <summary>
    /// Writes a line that ends a reply, and only then lets the log out. The person may have left their row open, by a
    /// stop or by the end of the input, and this line is what ends it.
    /// </summary>
    private void WriteBeforeLog(string text, Style style)
    {
        console.Write($"{text}{Environment.NewLine}", style);
        _isAsking = false;
        console.LetLogGo();
    }

    /// <summary>Keeps the log away from the row that is the person's next.</summary>
    private void HoldLog()
    {
        LetLogGo();
        console.HoldLog();
    }

    /// <summary>Lets the log out under the person's line, when one was asked for and has come.</summary>
    private void LetLogGo()
    {
        if (!_isAsking) return;
        _isAsking = false;
        console.LetLogGo();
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
