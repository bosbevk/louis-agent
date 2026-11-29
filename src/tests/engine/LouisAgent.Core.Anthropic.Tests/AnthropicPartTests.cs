using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Llm.Providers;

namespace LouisAgent.Core.Anthropic.Tests;

/// <summary>F140.1, step 5: <c>Anthropic()</c> names Claude as a provider on the builder.</summary>
public class AnthropicPartTests
{
    /// <summary>The builder's services hold Anthropic's provider, and only it.</summary>
    [Test]
    public void Anthropic_IsTheProviderTheServicesHold() =>
        Assert.That(new LouisAgentBuilder().Anthropic().BuildServices().Providers,
            Is.EqualTo(new ILlmProvider[] { AnthropicProvider.Instance }));
}
