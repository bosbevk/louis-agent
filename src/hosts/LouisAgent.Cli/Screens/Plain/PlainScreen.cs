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
        _output.WriteLine(BannerOf(look.Name));
        _output.WriteLine(MessageText.Format(CliUserText.BannerHelp));
        // The commands bring the blank line after them, and the table goes above it.
        _output.Write(MessageText.Format(CliUserText.BannerCommands).TrimEnd('\n'));
        foreach (string row in PlainTable.RowsOf(look.Status)) _output.Write($"\n{row}");
        _output.WriteLine("\n");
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

    /// <summary>The plain screen changes nothing that outlasts a line, so it has nothing to put back.</summary>
    public void Dispose()
    {
    }

    /// <summary>The first line: the program's name, or the chat's own when the program gave none.</summary>
    private static string BannerOf(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return MessageText.Format(CliUserText.Banner);
        var program = new ProgramBannerHoles(VisibleText.Escape(name));
        return MessageText.Format(CliUserText.ProgramBanner, program);
    }

    /// <summary>A tool's status in grey.</summary>
    private void ShowStatus(string status) => _grey.Write(() => _output.WriteLine(StatusLine.Of(status)));
}
