using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Llm.Providers;

namespace LouisAgent.Core.Ollama.Tests;

/// <summary>F140.1, step 5: <c>Ollama()</c> names a local model through Ollama as a provider on the builder.</summary>
public class OllamaPartTests
{
    /// <summary>The builder's services hold Ollama's provider, and only it.</summary>
    [Test]
    public void Ollama_IsTheProviderTheServicesHold() =>
        Assert.That(new LouisAgentBuilder().Ollama().BuildServices().Providers,
            Is.EqualTo(new ILlmProvider[] { OllamaProvider.Instance }));
}
