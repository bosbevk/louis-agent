using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Messages.Holes.Screen;
using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Text;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Turns;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli.Replies;

/// <summary>
/// Walks one reply as it streams and tells the screen each piece, with where the lines break, and gives back the calls
/// it ended waiting on.
/// </summary>
/// <param name="screen">What shows the pieces.</param>
/// <param name="calls">What became of each call, remembered for the whole chat.</param>
internal sealed class TurnPrinter(IChatScreen screen, CallStates calls)
{
    /// <summary>Shows the whole turn: thinking, answer, and a line for each tool call and what became of it.</summary>
    public async Task<List<ToolApprovalRequestContent>> PrintAsync(IAsyncEnumerable<ChatResponseUpdate> turn)
    {
        var asked = new List<ToolApprovalRequestContent>();
        bool midLine = false, inThinking = false;
        try
        {
            // Every piece of every update, in the order they came, as one stream.
            await using var pieces = turn.SelectMany(update => update.Contents).GetAsyncEnumerator();
            while (await TryTakeNextAsync(pieces))
            {
                switch (pieces.Current)
                {
                    case ApprovalsWrittenOverContent dropped:
                        calls.CountDropped(dropped);
                        break;
                    case ToolApprovalRequestContent request:
                        asked.Add(request);
                        break;
                    case TextReasoningContent { Text.Length: > 0 } thinking:
                        calls.Settle();
                        screen.ShowThinking(thinking.Text);
                        midLine = !thinking.Text.EndsWith('\n');
                        inThinking = true;
                        break;
                    case TextContent { Text.Length: > 0 } text:
                        calls.Settle();
                        // Separates the thinking from the answer that follows it.
                        if (inThinking) screen.ShowAnswer(midLine ? "\n\n" : "\n");
                        inThinking = false;
                        screen.ShowAnswer(text.Text);
                        midLine = !text.Text.EndsWith('\n');
                        break;
                    case FunctionCallContent call:
                        calls.Open(call);
                        if (midLine) screen.BreakLine();
                        inThinking = false;
                        var called = new ToolCallStatusHoles(call.Name, ToolCallText.Describe(call.Arguments));
                        screen.ShowCall(called);
                        midLine = false;
                        break;
                    case FunctionResultContent result:
                        // What the model wrote after the call has its own line, and so has the result.
                        if (midLine) screen.BreakLine();
                        midLine = inThinking = false;
                        ShowResult(calls.End(result), result.Result?.ToString());
                        break;
                }
            }
        }
        finally
        {
            // However the reply ended, a stop and an error too, a call still open gets its line, on a line of its own.
            var cutOff = calls.CutOff();
            if (cutOff.Count > 0 && midLine)
            {
                screen.BreakLine();
                midLine = false;
            }

            foreach (var ended in cutOff) ShowResult(ended, answer: null);
        }

        // The question never shares a line with what the model wrote, before the call or after it.
        if (asked.Count > 0 && midLine) screen.BreakLine();
        return asked;
    }

    /// <summary>
    /// Takes the reply's next piece, and has the screen show the wait for it. By the time the piece is here nothing of
    /// that wait is left.
    /// </summary>
    private async ValueTask<bool> TryTakeNextAsync(IAsyncEnumerator<AIContent> pieces)
    {
        // Before the piece is asked for, since a tool may do all its work before the asking comes back.
        await using var waiting = screen.ShowWaiting(calls.Running);
        return await pieces.MoveNextAsync();
    }

    /// <summary>
    /// Shows how a call ended: in the chat's own words when it never ran or may have, else with what the tool said.
    /// </summary>
    private void ShowResult(EndedCall ended, string? answer)
    {
        string outcome = MessageText.Format(WordFor(ended.Outcome));
        string said = ReasonFor(ended.Outcome) is { } reason
            ? MessageText.Format(reason)
            : ShownAnswer.ReadLineOf(answer);
        if (ended.Call is not { } call)
        {
            var result = new ToolResultStatusHoles(outcome, said);
            screen.ShowResult(ended.Outcome, result);
            return;
        }

        var named = new NamedToolResultStatusHoles(outcome, call, said);
        screen.ShowResult(ended.Outcome, named);
    }

    /// <summary>The word an outcome is shown with.</summary>
    private static CliUserText WordFor(ToolOutcome outcome) => outcome switch
    {
        ToolOutcome.Done => CliUserText.ToolDone,
        ToolOutcome.Failed => CliUserText.ToolFailed,
        ToolOutcome.Refused => CliUserText.ToolRefused,
        ToolOutcome.NotRun => CliUserText.ToolNotRun,
        ToolOutcome.MayHaveRun => CliUserText.ToolMayHaveRun,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null)
    };

    /// <summary>The chat's own reason after that word; none where the tool's answer stands there.</summary>
    private static CliUserText? ReasonFor(ToolOutcome outcome) => outcome switch
    {
        ToolOutcome.Refused => CliUserText.PersonSaidNo,
        ToolOutcome.NotRun => CliUserText.QuestionLeftUnanswered,
        ToolOutcome.MayHaveRun => CliUserText.StoppedBeforeItsAnswer,
        _ => null
    };
}
