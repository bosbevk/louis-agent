using LouisAgent.Abstractions.Messages;
using LouisAgent.Choices;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Text;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli;

/// <summary>
/// Puts the calls the host's policy asks about to the person in the console: yes, yes for this chat, or no. Only a yes
/// lets a call run; a blank line or anything else is a no.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
internal sealed class ConsoleAsk(TextReader input, TextWriter output)
{
    /// <summary>
    /// Asks about each call in turn and gives every answer, in the same order, or none at all when the input ends
    /// first. A stop throws, so the answers given before it count for nothing.
    /// </summary>
    public IReadOnlyList<ApprovalChoice>? AskEach(IReadOnlyList<ToolApprovalRequestContent> requests,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var answers = new List<ApprovalChoice>();
        foreach (var request in requests)
        {
            var answer = Ask(request);
            // A stop at a question may still leave a line to read, so it is looked for before the line counts.
            cancellationToken.ThrowIfCancellationRequested();
            if (answer is not { } choice) return null;
            answers.Add(choice);
        }

        return answers;
    }

    /// <summary>Asks about the call and reads the answer from the next line; none when the input has ended.</summary>
    public ApprovalChoice? Ask(ToolApprovalRequestContent request)
    {
        if (request.ToolCall is not FunctionCallContent call) return ApprovalChoice.Rejected;
        var asked = new AskToRunHoles(WholeCallText.DescribeName(call.Name),
            WholeCallText.DescribeArguments(call.Arguments));
        output.Write(MessageText.Format(CliUserText.AskToRun, asked));

        if (input.ReadLine() is not { } typed) return null;
        if (!SettingChoice.TryParse(typed.Trim(), out ConsoleAnswer? answer)) return ApprovalChoice.Rejected;
        return answer switch
        {
            ConsoleAnswer.Yes => ApprovalChoice.Approved,
            ConsoleAnswer.ForThisChat => ApprovalChoice.ApprovedForThisChat,
            _ => ApprovalChoice.Rejected
        };
    }
}
