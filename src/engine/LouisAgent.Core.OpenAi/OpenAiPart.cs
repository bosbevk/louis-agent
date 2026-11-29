using LouisAgent.Core.Hosting.Builder;

namespace LouisAgent.Core.OpenAi;

/// <summary>Any server that speaks OpenAI's chat API as a part of the host (F140.1): <c>agent.OpenAi()</c>.</summary>
public static class OpenAiPart
{
    /// <summary>Names the OpenAI-compatible provider.</summary>
    public static LouisAgentBuilder OpenAi(this LouisAgentBuilder agent) =>
        agent.Provider(OpenAiCompatibleProvider.Instance);
}
