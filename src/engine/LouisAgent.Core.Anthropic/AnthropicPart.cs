using LouisAgent.Core.Hosting.Builder;

namespace LouisAgent.Core.Anthropic;

/// <summary>Claude as a part of the host (F140.1): <c>agent.Anthropic()</c> on the builder.</summary>
public static class AnthropicPart
{
    /// <summary>Names Anthropic's provider.</summary>
    public static LouisAgentBuilder Anthropic(this LouisAgentBuilder agent) =>
        agent.Provider(AnthropicProvider.Instance);
}
