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
/// it: through the audit of the tool it names, else, for a name no tool has, through the engine's own record. A request
/// the record can't take, one about something other than a function's call too, throws, so the turn stops before
/// anyone sees it.
/// </summary>
/// <param name="registry">The engine's tools, whose record a name none of them has is written to.</param>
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
