using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Agent.Audit;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Messages.Holes.Approvals;
using LouisAgent.Core.Agent.Messages.Holes.Audit;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Audit.Sinks;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Approvals;

/// <summary>
/// A tool the host's policy refuses in this chat: it stays in the chat's list, as the model was first sent it, but a
/// call to it never runs, is on the audit record as refused, and answers that this chat may not use it.
/// </summary>
/// <remarks>
/// Decorator (Gang of Four), on Microsoft.Extensions.AI's <see cref="DelegatingAIFunction"/>, as <c>FrozenTool</c>
/// is: the name, description, schema and effect are the inner tool's, so the tool list the model reads doesn't change,
/// and only the call is answered instead of run, so the agent hears a refusal as a refusal.
/// </remarks>
/// <param name="inner">The tool refused.</param>
/// <param name="reason">Why: the policy refused it, or a visitor may approve nothing.</param>
internal sealed class RefusedTool(AIFunction inner, DecisionKind reason) : DelegatingAIFunction(inner)
{
    /// <summary>
    /// Writes the refusal on the record, then answers that this chat may not use the tool, and never runs it.
    /// </summary>
    protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        // A refusal the record can't take is still a refusal, and the model reads that the audit is unavailable: a
        // tool with no audit around it has no record to write to, so it answers the same.
        if (AuditedTool.Inside(InnerFunction) is not { } audit)
            return DescribeUnrecorded();

        try
        {
            await audit.DecideAsync(reason, AuditedTool.ModelCallId, request: null, arguments, cancellationToken);
        }
        catch (AuditUnavailableException failure)
        {
            audit.WarnNotRecorded(failure);
            return DescribeUnrecorded();
        }

        var refused = new ToolRefusedHoles(Name);
        return MessageText.Format(AgentToolMessage.ToolRefused, refused);
    }

    /// <summary>Tells the model the refusal couldn't be recorded, so the audit is unavailable.</summary>
    private string DescribeUnrecorded()
    {
        var unrecorded = new AuditUnavailableHoles(Name);
        return MessageText.Format(AgentToolMessage.AuditUnavailable, unrecorded);
    }
}
