using LouisAgent.Abstractions.Messages;
using LouisAgent.Choices;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli;

/// <summary>
/// Puts a call the host's policy asks about to the person in the console: yes, yes for this chat, or no. Only a yes
/// lets it run; a blank line, anything else, or a closed input is a no.
/// </summary>
internal sealed class ConsoleAsk(TextReader input, TextWriter output)
{
    /// <summary>Asks about the call and reads the answer from the next line.</summary>
    public ApprovalChoice Ask(ToolApprovalRequestContent request)
    {
        if (request.ToolCall is not FunctionCallContent call) return ApprovalChoice.Rejected;
        var asked = new AskToRunHoles(call.Name, ToolCallText.Describe(call.Arguments));
        output.Write(MessageText.Format(CliUserText.AskToRun, asked));

        string? typed = input.ReadLine()?.Trim();
        if (!SettingChoice.TryParse(typed, out ConsoleAnswer? answer)) return ApprovalChoice.Rejected;
        return answer switch
        {
            ConsoleAnswer.Yes => ApprovalChoice.Approved,
            ConsoleAnswer.ForThisChat => ApprovalChoice.ApprovedForThisChat,
            _ => ApprovalChoice.Rejected
        };
    }
}
