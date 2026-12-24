using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Looks;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Messages.Holes.Screen;
using LouisAgent.Cli.Text;

namespace LouisAgent.Cli.Screens.Plain;

/// <summary>
/// The chat as plain text with one grey: the answer, the thinking and the tool lines on stdout, and what a turn cost
/// on stderr, so a script reading a single prompt's reply isn't given it.
/// </summary>
/// <param name="output">Where the answer goes: the console's, unless a test hands its own.</param>
/// <param name="grey">How the grey is written: the console's, unless a test hands its own.</param>
internal sealed class PlainScreen(TextWriter? output = null, GreyText? grey = null) : IChatScreen
{
    /// <summary>
    /// Where everything on stdout goes, as text alone, so nothing a model or a tool wrote can drive the terminal.
    /// </summary>
    private readonly PlainTextWriter _output = new(output ?? Console.Out);

    /// <summary>What the quieter lines are written in.</summary>
    private readonly GreyText _grey = grey ?? GreyText.OfConsole();

    /// <inheritdoc/>
    public void ShowWelcome(CliLook look, string? opening)
    {
        var words = WelcomeWords.Of(look);
        var program = new ProgramBannerHoles(words.Title);
        _output.WriteLine(MessageText.Format(CliUserText.ProgramBanner, program));
        foreach (string row in words.ListUnderTitle()) _output.WriteLine(row);
        _output.WriteLine(MessageText.Format(CliUserText.BannerHelp));
        foreach (string row in PlainTable.RowsOf(look.Status)) _output.WriteLine(row);
        _output.WriteLine();
        PlainOpening.Write(_output, opening);
    }

    /// <inheritdoc/>
    public void ShowPromptOpening(string? opening) => PlainOpening.Write(Console.Error, opening);

    /// <inheritdoc/>
    public void AskForMessage() => _output.Write(MessageText.Format(CliUserText.YouPrompt));

    /// <inheritdoc/>
    public void StartReply() => _output.Write(MessageText.Format(CliUserText.AssistantPrompt));

    /// <inheritdoc/>
    public void EndReply() => _output.WriteLine("\n");

    /// <summary>Plain text has nothing that moves, so a wait shows nothing.</summary>
    public IAsyncDisposable? ShowWaiting(IReadOnlyList<string> running) => null;

    /// <inheritdoc/>
    public void ShowThinking(string text) => _grey.Write(() => _output.Write(text));

    /// <inheritdoc/>
    public void ShowAnswer(string text) => _output.Write(text);

    /// <inheritdoc/>
    public void BreakLine() => _output.WriteLine();

    /// <inheritdoc/>
    public void ShowCall(ToolCallStatusHoles call) =>
        ShowStatus(MessageText.Format(CliUserText.ToolCallStatus, call));

    /// <inheritdoc/>
    public void ShowResult(ToolOutcome outcome, ToolResultStatusHoles result) =>
        ShowStatus(MessageText.Format(CliUserText.ToolResultStatus, result));

    /// <inheritdoc/>
    public void ShowResult(ToolOutcome outcome, NamedToolResultStatusHoles result) =>
        ShowStatus(MessageText.Format(CliUserText.NamedToolResultStatus, result));

    /// <inheritdoc/>
    public void ShowQuestion(AskToRunHoles call) => _output.Write(MessageText.Format(CliUserText.AskToRun, call));

    /// <summary>.NET reads the lines of a plain chat, and nothing but a key ends that.</summary>
    public void EndRead()
    {
    }

    /// <inheritdoc/>
    public void ShowNotice(ChatNotice kind, string text) =>
        // A command's reply stands apart, between blank lines; the chat's other words bring their own.
        _output.WriteLine(kind is ChatNotice.CommandReply ? $"\n{text}\n" : text);

    /// <inheritdoc/>
    public void ShowUsage(string line) => _grey.Write(() =>
    {
        Console.Error.WriteLine(line);
        Console.Error.WriteLine();
    });

    /// <summary>The plain screen changes nothing that outlasts a line, so it has nothing to put back.</summary>
    public void Dispose()
    {
    }

    /// <summary>A tool's status in grey.</summary>
    private void ShowStatus(string status) => _grey.Write(() => _output.WriteLine(StatusLine.Of(status)));
}
