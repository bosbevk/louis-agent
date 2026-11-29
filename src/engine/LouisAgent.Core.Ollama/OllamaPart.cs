using LouisAgent.Core.Hosting.Builder;

namespace LouisAgent.Core.Ollama;

/// <summary>
/// A local model through Ollama as a part of the host (F140.1): <c>agent.Ollama()</c> on the builder.
/// </summary>
public static class OllamaPart
{
    /// <summary>Names Ollama's provider.</summary>
    public static LouisAgentBuilder Ollama(this LouisAgentBuilder agent) => agent.Provider(OllamaProvider.Instance);
}
