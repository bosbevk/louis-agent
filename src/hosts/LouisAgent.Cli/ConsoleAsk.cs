using LouisAgent.Choices;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Plain;
using LouisAgent.Cli.Text;
using LouisAgent.Core.Agent.Approvals.Questions;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli;

/// <summary>
/// Puts the calls the host's policy asks about to the person in the console: yes, yes for this chat, or no. Only a yes
/// that was offered lets a call run; a blank line or anything else is a no.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
/// <param name="input">Where the person's answers come from.</param>
/// <param name="screen">What shows each question.</param>
/// <param name="clock">Times the wait for a stop; the computer's own, unless a test hands its own.</param>
internal sealed class ConsoleAsk(TextReader input, IChatScreen screen, TimeProvider? clock = null)
{
    /// <summary>Asks on a plain screen that writes to the given writer.</summary>
    public ConsoleAsk(TextReader input, TextWriter output, TimeProvider? clock = null)
        : this(input, new PlainScreen(output), clock)
    {
    }

    /// <summary>How long a stop may take to follow the read it ended.</summary>
    internal static readonly TimeSpan StopFollowsWithin = TimeSpan.FromSeconds(1);

    /// <summary>Times the wait for a stop.</summary>
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    /// <summary>
    /// Asks about each call in turn and gives every answer, in the same order, or none at all when the input ends
    /// first. A stop throws, so the answers given before it count for nothing.
    /// </summary>
    public async Task<IReadOnlyList<ApprovalChoice>?> AskEachAsync(IReadOnlyList<ToolApprovalRequestContent> requests,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var answers = new List<ApprovalChoice>();
        foreach (var request in requests)
        {
            var answer = Ask(request, cancellationToken);
            // A stop at a question may still leave a line to read, so it is looked for before the line counts.
            cancellationToken.ThrowIfCancellationRequested();
            if (answer is { } choice)
            {
                answers.Add(choice);
                continue;
            }

            // Windows ends the read before it tells us of the Ctrl+C, so no line may still be a stop: that throws here.
            await Task.Delay(StopFollowsWithin, _clock, cancellationToken);
            return null;
        }

        return answers;
    }

    /// <summary>
    /// Asks about the call and reads the answer from the next line; none when the input has ended, or when a stop ended
    /// the read.
    /// </summary>
    public ApprovalChoice? Ask(ToolApprovalRequestContent request, CancellationToken cancellationToken = default)
    {
        if (request.ToolCall is not FunctionCallContent call) return ApprovalChoice.Rejected;
        var asked = new AskToRunHoles(WholeCallText.DescribeName(call.Name),
            WholeCallText.DescribeArguments(call.Arguments));
        bool isAskedEachTime = AskedEachTime.On(request);
        screen.ShowQuestion(asked, isAskedEachTime);

        // Set once the question stands there, so a stop that came while it was drawn ends its read too.
        using var stop = cancellationToken.Register(screen.EndRead);
        if (input.ReadLine() is not { } typed) return null;
        if (!SettingChoice.TryParse(typed.Trim(), out ConsoleAnswer? answer)) return ApprovalChoice.Rejected;
        return answer switch
        {
            ConsoleAnswer.Yes => ApprovalChoice.Approved,
            // Not offered on a call asked about every time, so it is a no there: passed on, the engine would refuse
            // it and leave the question open.
            ConsoleAnswer.ForThisChat when !isAskedEachTime => ApprovalChoice.ApprovedForThisChat,
            _ => ApprovalChoice.Rejected
        };
    }
}
