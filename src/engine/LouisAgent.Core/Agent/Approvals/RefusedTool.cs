using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Messages.Holes.Approvals;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Approvals;

/// <summary>
/// A tool the host's policy refuses in this chat: it stays in the chat's list, as the model was first sent it, but a
/// call to it never runs and answers that this chat may not use it.
/// </summary>
/// <remarks>
/// Decorator (Gang of Four), on Microsoft.Extensions.AI's <see cref="DelegatingAIFunction"/>, as <c>FrozenTool</c>
/// is: the name, description, schema and effect are the inner tool's, so the tool list the model reads doesn't change,
/// and only the call is answered instead of run, so the agent hears a refusal as a refusal.
/// </remarks>
internal sealed class RefusedTool(AIFunction inner) : DelegatingAIFunction(inner)
{
    /// <summary>Answers that this chat may not use the tool, and never runs it.</summary>
    protected override ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        var refused = new ToolRefusedHoles(Name);
        return ValueTask.FromResult<object?>(MessageText.Format(AgentToolMessage.ToolRefused, refused));
    }
}
