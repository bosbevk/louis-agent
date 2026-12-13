using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.Core.Audit.Messages;
using LouisAgent.Core.Audit.Messages.Holes.Requests;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Audit.Sinks;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Audit.Decisions;

/// <summary>
/// Puts each request for approval the tool loop makes on the record before the person is shown it or the chat keeps
/// it, and each person's answer before what it allows runs, on the record every tool of the engine writes to. A line
/// the record can't take throws, so the turn stops there.
/// </summary>
/// <param name="registry">The engine's tools, whose record an answer, and a name none of them has, is written to.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
internal sealed class TurnDecisions(ToolRegistry registry)
{
    /// <summary>Writes an asked line for each request among these contents, in their order.</summary>
    public async Task AskedAsync(IEnumerable<AIContent> contents, CancellationToken cancellationToken)
    {
        foreach (var request in contents.OfType<ToolApprovalRequestContent>())
        {
            // A request about anything but a function's call can't say what its approval would run, so its line
            // can't be written, and the turn stops as it does for any request the record can't take.
            if (request.ToolCall is not FunctionCallContent call)
            {
                var notAFunction = new RequestNotAFunctionCallHoles(request.RequestId, request.ToolCall.GetType().Name);
                throw new AuditUnavailableException(MessageText.Format(AuditErrorMessage.RequestNotAFunctionCall,
                    notAFunction));
            }

            await AskedAsync(request.RequestId, call, cancellationToken);
        }
    }

    /// <summary>
    /// Writes a line for each answer that took effect as the turn opened, in order, before the model is asked or any
    /// call they approve runs. An answer stays waiting until its line is written, so one the record can't take throws
    /// and stops the turn, and goes on the record with the next turn.
    /// </summary>
    public async Task AnsweredAsync(GivenAnswers given, TurnTools turn, CancellationToken cancellationToken)
    {
        foreach (GivenAnswer answer in given.Unrecorded)
        {
            // The tool named as its request's line named it: the turn's own by that exact name, else made up.
            bool sent = turn.Tools.Any(tool => tool.Name == answer.Call.Name);
            await registry.RecordAnswerAsync(answer, turn.Authority, sent, cancellationToken);
            given.Recorded(answer);
        }
    }

    /// <summary>Writes one call's asked line, its arguments kept as its tool's audit keeps them.</summary>
    private Task AskedAsync(string request, FunctionCallContent call, CancellationToken cancellationToken)
    {
        // The tool as the turn sends it, by the exact name the tool loop looks it up by.
        AITool? tool = TurnTools.Current?.Tools.FirstOrDefault(sent => sent.Name == call.Name);
        if (tool is not null && AuditedTool.Inside(tool) is { } audit)
            return audit.DecideAsync(DecisionKind.Asked, call.CallId, request, new AIFunctionArguments(call.Arguments),
                cancellationToken);

        return registry.DecideUnknownAsync(DecisionKind.Asked, call, request, cancellationToken);
    }
}
