using LouisAgent.Choices;

namespace LouisAgent.Acp.Protocol.Prompts;

/// <summary>
/// Our answer to <c>session/prompt</c> once its turn is over: why it stopped, as the protocol says it.
/// </summary>
internal sealed record PromptReply(string StopReason)
{
    /// <summary>The answer for a turn that stopped for this reason.</summary>
    public static PromptReply Of(StopReason reason) => new(reason.Wire());
}
