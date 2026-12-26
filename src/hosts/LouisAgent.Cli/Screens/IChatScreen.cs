using LouisAgent.Cli.Looks;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Messages.Holes.Screen;

namespace LouisAgent.Cli.Screens;

/// <summary>
/// What the chat tells a screen happened, for the screen to show as it sees fit. A piece of the model's text may hold
/// anything, so a screen shows it as text alone. Closing it gives the terminal back as it was, and doing so twice is
/// safe.
/// </summary>
/// <remarks>
/// Strategy: the chat decides what happens and a screen how it looks, so a test can hold the chat with no terminal and
/// a second look needs no second chat.
/// </remarks>
internal interface IChatScreen : IDisposable
{
    /// <summary>Opens a chat: what it is, how to use it, what is working, and what the program has to say.</summary>
    void ShowWelcome(CliLook look, string? opening);

    /// <summary>The program's opening alone, kept apart from a single prompt's reply.</summary>
    void ShowPromptOpening(string? opening);

    /// <summary>Asks the person for their next message.</summary>
    void AskForMessage();

    /// <summary>A reply is about to come.</summary>
    void StartReply();

    /// <summary>The reply has come whole.</summary>
    void EndReply();

    /// <summary>
    /// The chat waits for the reply's next piece, and shows nothing else until it lets go of what this gives back. A
    /// screen that shows no wait gives nothing.
    /// </summary>
    /// <param name="running">The tools that run now, by name; none when the model is at work.</param>
    IAsyncDisposable? ShowWaiting(IReadOnlyList<string> running);

    /// <summary>A piece of the model's thinking.</summary>
    void ShowThinking(string text);

    /// <summary>A piece of the model's answer.</summary>
    void ShowAnswer(string text);

    /// <summary>Ends the line that is being written.</summary>
    void BreakLine();

    /// <summary>The model called a tool.</summary>
    void ShowCall(ToolCallStatusHoles call);

    /// <summary>The one tool call that was open ended.</summary>
    void ShowResult(ToolOutcome outcome, ToolResultStatusHoles result);

    /// <summary>One of several tool calls open together ended, so it says which.</summary>
    void ShowResult(ToolOutcome outcome, NamedToolResultStatusHoles result);

    /// <summary>
    /// Puts a call that waits to the person; their answer is the next line they type. A call asked about every time is
    /// offered no yes for this chat.
    /// </summary>
    void ShowQuestion(AskToRunHoles call, bool isAskedEachTime = false);

    /// <summary>
    /// Ends the read for the line the person was asked for, begun or not, so no line comes. Only a screen they type on
    /// key by key can do that, and once their line has come there is nothing to end.
    /// </summary>
    void EndRead();

    /// <summary>Something the chat itself has to say.</summary>
    void ShowNotice(ChatNotice kind, string text);

    /// <summary>What a turn cost.</summary>
    void ShowUsage(string line);
}
