using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Screens;
using LouisAgent.Core.Agent.Turns;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli.Replies;

/// <summary>
/// Walks one reply as it streams and tells the screen each piece, with where the lines break, and gives back the calls
/// it ended waiting on.
/// </summary>
/// <param name="screen">What shows the pieces.</param>
internal sealed class TurnPrinter(IChatScreen screen)
{
    /// <summary>Shows the whole turn: thinking, answer, and a line for each tool call and its result.</summary>
    public async Task<List<ToolApprovalRequestContent>> PrintAsync(IAsyncEnumerable<ChatResponseUpdate> turn)
    {
        var asked = new List<ToolApprovalRequestContent>();
        bool midLine = false, inThinking = false;
        // Every piece of every update, in the order they came, as one stream.
        await foreach (var content in turn.SelectMany(update => update.Contents))
        {
            switch (content)
            {
                case ToolApprovalRequestContent request:
                    asked.Add(request);
                    break;
                case TextReasoningContent { Text.Length: > 0 } thinking:
                    screen.ShowThinking(thinking.Text);
                    midLine = !thinking.Text.EndsWith('\n');
                    inThinking = true;
                    break;
                case TextContent { Text.Length: > 0 } text:
                    // Separates the thinking from the answer that follows it.
                    if (inThinking) screen.ShowAnswer(midLine ? "\n\n" : "\n");
                    inThinking = false;
                    screen.ShowAnswer(text.Text);
                    midLine = !text.Text.EndsWith('\n');
                    break;
                case FunctionCallContent call:
                    if (midLine) screen.BreakLine();
                    inThinking = false;
                    var called = new ToolCallStatusHoles(call.Name, ToolCallText.Describe(call.Arguments));
                    screen.ShowCall(called);
                    midLine = false;
                    break;
                case FunctionResultContent result:
                    var outcome = result.Exception is null ? CliUserText.ToolDone : CliUserText.ToolFailed;
                    var ended = new ToolResultStatusHoles(MessageText.Format(outcome),
                        ReadFirstLine(result.Result?.ToString()));
                    screen.ShowResult(ended);
                    break;
            }
        }

        // The question never shares a line with what the model wrote, before the call or after it.
        if (asked.Count > 0 && midLine) screen.BreakLine();
        return asked;
    }

    /// <summary>The first line of a tool's answer, trimmed; nothing when it gave none.</summary>
    private static string ReadFirstLine(string? text) => (text ?? string.Empty).Split('\n', 2)[0].Trim();
}
