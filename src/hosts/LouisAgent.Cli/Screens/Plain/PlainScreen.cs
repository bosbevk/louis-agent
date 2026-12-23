using LouisAgent.Abstractions.Messages;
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
    /// <summary>How long a tool's status line may be before it is cut, so one call can't fill the screen.</summary>
    private const int MaxStatusChars = 160;

    /// <summary>
    /// Where everything on stdout goes, as text alone, so nothing a model or a tool wrote can drive the terminal.
    /// </summary>
    private readonly PlainTextWriter _output = new(output ?? Console.Out);

    /// <summary>What the quieter lines are written in.</summary>
    private readonly GreyText _grey = grey ?? GreyText.OfConsole();

    /// <inheritdoc/>
    public void ShowWelcome(string? opening)
    {
        _output.WriteLine(MessageText.Format(CliUserText.Banner));
        _output.WriteLine(MessageText.Format(CliUserText.BannerHelp));
        _output.WriteLine(MessageText.Format(CliUserText.BannerCommands));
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

    /// <summary>A status in grey, on one line whatever it holds, cut short when it runs long.</summary>
    private void ShowStatus(string status) => _grey.Write(() =>
    {
        string line = PlainTextWriter.EscapeToOneLine(status);
        _output.WriteLine(line.Length > MaxStatusChars ? $"{line[..MaxStatusChars]}..." : line);
    });
}
