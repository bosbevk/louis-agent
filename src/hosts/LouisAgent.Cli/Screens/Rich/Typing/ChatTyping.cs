using LouisAgent.Abstractions.Logging;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Screens.Rich.LastRow;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.Logging;
using Spectre.Console;

namespace LouisAgent.Cli.Screens.Rich.Typing;

/// <summary>
/// What a person types in one open chat. Each line is shown key by key on the row that asks for it, and handed over at
/// their Enter.
/// </summary>
/// <remarks>
/// Whoever reads a line can't know what it is for, since a program's own reader may stand in between. So the screen
/// says it beforehand: a message can be brought back later, and an answer can't, which is what a line is when nothing
/// was said.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
internal sealed class ChatTyping : IDisposable
{
    /// <summary>Held while the read that comes next is set, taken up or ended.</summary>
    private readonly Lock _lock = new();

    /// <summary>The way to the terminal.</summary>
    private readonly RichConsole _console;

    /// <summary>Where the keys come from.</summary>
    private readonly Keyboard _keyboard;

    /// <summary>Shows the line while it is typed.</summary>
    private readonly PacedRows _rows;

    /// <summary>The messages of this chat, for Up and Down to bring back.</summary>
    private readonly LineHistory _messages = new();

    /// <summary>What the chat asks for now; nothing once it has its line.</summary>
    private AskedLine? _asked;

    /// <summary>What is left of a line whose characters are taken one by one, its line break too.</summary>
    private string _rest = string.Empty;

    /// <summary>The last key was a carriage return, so a line feed right after it is part of the same break.</summary>
    private bool _endedOnReturn;

    /// <summary>A line was read here, or the warning that one wasn't has been given.</summary>
    private bool _isRead;

    /// <summary>The chat has closed.</summary>
    private bool _isClosed;

    /// <summary>Begins with nothing typed.</summary>
    /// <param name="console">The way to the terminal.</param>
    /// <param name="keyboard">Where the keys come from.</param>
    /// <param name="clock">Times how often a line is drawn.</param>
    public ChatTyping(RichConsole console, Keyboard keyboard, TimeProvider clock)
    {
        _console = console;
        _keyboard = keyboard;
        _rows = new PacedRows(console, clock);
    }

    /// <summary>The chat has closed, so it takes no line any more.</summary>
    public bool IsClosed
    {
        get
        {
            lock (_lock) return _isClosed;
        }
    }

    /// <summary>The next line is a message. Say it once the words that ask for it stand on the screen.</summary>
    /// <param name="prompt">Those words.</param>
    /// <param name="style">What they are written in.</param>
    public void ExpectMessage(string prompt, Style style)
    {
        _keyboard.LetThrough();
        Expect(new AskedLine(prompt, style) { History = _messages });
    }

    /// <summary>
    /// The next line answers a question. Say it once the question stands on the screen, since all that was typed before
    /// this is thrown away.
    /// </summary>
    /// <param name="prompt">The words on the row they answer on.</param>
    /// <param name="style">What those are written in.</param>
    public void ExpectAnswer(string prompt, Style style)
    {
        _keyboard.ThrowAway();
        lock (_lock) _rest = string.Empty;
        Expect(new AskedLine(prompt, style));
    }

    /// <summary>
    /// Ends the read that was asked for, begun or not, with no line. Once the chat has its line this does nothing.
    /// </summary>
    public void EndRead()
    {
        lock (_lock) _asked?.Ended.Cancel();
    }

    /// <summary>Waits for a line; none when the read is ended or no line comes any more.</summary>
    public string? ReadLine()
    {
        lock (_lock)
        {
            if (_rest.Length > 0)
            {
                string line = _rest.TrimEnd('\r', '\n');
                _rest = string.Empty;
                return line;
            }
        }

        return TypeLine();
    }

    /// <summary>
    /// Takes what is there of a line, and waits for one where nothing is. It never waits for the line after it.
    /// </summary>
    /// <returns>How many characters it took, or zero when no line comes any more.</returns>
    public int Read(Span<char> buffer)
    {
        if (buffer.IsEmpty) return 0;
        if (Peek() < 0)
        {
            if (TypeLine() is not { } line) return 0;
            lock (_lock) _rest = $"{line}{Environment.NewLine}";
        }

        lock (_lock)
        {
            int taken = Math.Min(buffer.Length, _rest.Length);
            _rest.AsSpan(0, taken).CopyTo(buffer);
            _rest = _rest[taken..];
            return taken;
        }
    }

    /// <summary>The next character of a line that came already, or minus one. It never waits.</summary>
    public int Peek()
    {
        lock (_lock) return _rest.Length > 0 ? _rest[0] : -1;
    }

    /// <summary>Ends the read that still waits, and takes no line any more.</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            _isClosed = true;
            _asked?.Ended.Cancel();
        }

        _rows.Dispose();
    }

    /// <summary>
    /// Has the next read ask for this line. It warns, once in a chat, when the line before it never came through here.
    /// </summary>
    private void Expect(AskedLine asked)
    {
        bool isPassedBy;
        lock (_lock)
        {
            // Nobody has to come for a line whose read was ended.
            isPassedBy = !_isRead && _asked is { Ended.IsCancellationRequested: false };
            _isRead |= isPassedBy;
            _asked = asked;
        }

        if (isPassedBy) AgentLogging.For<ChatTyping>().Log(LogLevel.Warning, CliLogMessage.ChatLinesPassedBy);
    }

    /// <summary>Has the person type a line, and shows it as they do.</summary>
    private string? TypeLine()
    {
        if (Begin() is not { } asked) return null;

        ShowEmpty(asked);
        var line = new TypedLine { History = asked.History };
        while (!line.IsFinished)
        {
            if (_keyboard.Take(asked.Ended.Token) is not { } key) return null;
            if (IsRestOfBreak(key)) continue;

            line.Press(key);
            if (line.IsFinished) break;
            _rows.TryShow(new TypedRows(asked.Prompt, asked.Style, line.Text, line.Cursor));
        }

        Finish(asked);
        if (line.IsEndOfInput) return null;

        _console.Write(Environment.NewLine, ScreenColours.Plain);
        return line.Text;
    }

    /// <summary>What to ask for now; nothing when that was ended already or the chat has closed.</summary>
    private AskedLine? Begin()
    {
        lock (_lock)
        {
            _isRead = true;
            if (_isClosed) return null;
            _asked ??= new AskedLine(string.Empty, ScreenColours.Plain);
            return _asked.Ended.IsCancellationRequested ? null : _asked;
        }
    }

    /// <summary>The line has come, so there is nothing left of this read to end.</summary>
    private void Finish(AskedLine asked)
    {
        lock (_lock)
        {
            if (_asked == asked) _asked = null;
        }
    }

    /// <summary>
    /// Has them type after the words that ask. Over a message the log can show from then on, and a question stays as it
    /// was drawn.
    /// </summary>
    private void ShowEmpty(AskedLine asked)
    {
        var empty = new TypedRows(asked.Prompt, asked.Style, string.Empty, cursor: 0);
        if (asked.Prompt.Length == 0 || !_console.TryTypeAfter(empty))
        {
            // Something else asks, such as a tool, and its words may stand where the chat can't see them.
            _console.Write(Environment.NewLine, ScreenColours.Plain);
            _rows.TryShow(empty);
        }

        if (asked.History is not null) _console.LetLogGo();
    }

    /// <summary>
    /// The key is the second half of a line break whose first half was a key too, as in a text pasted from Windows.
    /// </summary>
    private bool IsRestOfBreak(ConsoleKeyInfo key)
    {
        bool isRest = key.KeyChar is '\n' && _endedOnReturn;
        _endedOnReturn = key.KeyChar is '\r';
        return isRest;
    }

    /// <summary>A line the chat asks for.</summary>
    /// <param name="prompt">The words that ask for it; none when nothing was said about it.</param>
    /// <param name="style">What those are written in.</param>
    private sealed class AskedLine(string prompt, Style style)
    {
        /// <summary>The words that ask for it; none when nothing was said about it.</summary>
        public string Prompt { get; } = prompt;

        /// <summary>What those words are written in.</summary>
        public Style Style { get; } = style;

        /// <summary>Where a message is kept; none for an answer, which is never kept.</summary>
        public LineHistory? History { get; init; }

        /// <summary>Ends the wait for it, also before it began.</summary>
        public CancellationTokenSource Ended { get; } = new();
    }
}
