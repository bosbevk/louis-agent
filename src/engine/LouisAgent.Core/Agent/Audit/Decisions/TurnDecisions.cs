using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Messages.Holes.Audit;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.Core.Audit.Messages;
using LouisAgent.Core.Audit.Messages.Holes.Requests;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Agent.Audit.Decisions;

/// <summary>
/// Puts each request for approval on the record before the person is shown it, and each answer before what it allows
/// runs; a line the record can't take stops the turn. An answer whose turn stopped goes on the record late with a later
/// turn, after its call is closed as cut off, and while it still can't, it is warned of and never stops that turn.
/// </summary>
/// <param name="registry">The engine's tools, whose record an answer, and a name none of them has, is written to.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
internal sealed class TurnDecisions(ToolRegistry registry)
{
    /// <summary>The warning for an answer the record still can't take.</summary>
    private static readonly ILogger Log = AgentLogging.For<TurnDecisions>();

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
    /// Writes a line for each answer that waits for the record, in order, before the model is asked or any call they
    /// approve runs: an answer that took effect as the turn opened stops it when its line can't be written, and one a
    /// stopped turn left behind is written late, never stopping this one.
    /// </summary>
    public async Task AnsweredAsync(GivenAnswers given, TurnTools turn, CancellationToken cancellationToken)
    {
        IReadOnlyList<GivenAnswer> waiting = given.Unrecorded;
        try
        {
            foreach (GivenAnswer answer in waiting)
                await (given.IsLate(answer)
                    ? LateAsync(given, answer, turn, cancellationToken)
                    : RecordAsync(given, answer, turn, cancellationToken));
        }
        catch
        {
            // The turn they took effect in stops here, so the next turn's opening closes their calls as cut off and
            // writes them late.
            given.Late(waiting);
            throw;
        }
    }

    /// <summary>
    /// Writes an answer a stopped turn left off the record; one the record still can't take is warned of and waits for
    /// the turn after, never stopping this one, since its call is closed and never runs.
    /// </summary>
    private async Task LateAsync(GivenAnswers given, GivenAnswer answer, TurnTools turn,
        CancellationToken cancellationToken)
    {
        try
        {
            await RecordAsync(given, answer, turn, cancellationToken);
        }
        catch (AuditUnavailableException failure)
        {
            var notYet = new LateAnswerNotRecordedHoles(answer.Request, failure.Message);
            Log.Log(LogLevel.Warning, AgentLogMessage.LateAnswerNotRecorded, notYet);
        }
    }

    /// <summary>Writes one answer's line, and notes it on the record.</summary>
    private async Task RecordAsync(GivenAnswers given, GivenAnswer answer, TurnTools turn,
        CancellationToken cancellationToken)
    {
        // The tool named as its request's line named it: the turn's own by that exact name, else made up.
        bool sent = turn.Tools.Any(tool => tool.Name == answer.Call.Name);
        await registry.RecordAnswerAsync(answer, turn.Authority, sent, cancellationToken);
        given.Recorded(answer);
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
