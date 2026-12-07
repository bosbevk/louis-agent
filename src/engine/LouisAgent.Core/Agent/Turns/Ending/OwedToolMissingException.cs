using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Messages.Holes;

namespace LouisAgent.Core.Agent.Turns.Ending;

/// <summary>
/// The turn's answer never called the tool its identity ends each answer with, however often the model was asked, so
/// the turn fails here rather than leave the person with no next step.
/// </summary>
public sealed class OwedToolMissingException(string tool, int asks)
    : InvalidOperationException(Describe(tool, asks))
{
    /// <summary>The tool the answer owed.</summary>
    public string Tool { get; } = tool;

    /// <summary>What went wrong, in the agent's own error text.</summary>
    private static string Describe(string tool, int asks)
    {
        var missing = new OwedToolMissingHoles(tool, asks);
        return MessageText.Format(AgentErrorMessage.OwedToolMissing, missing);
    }
}
