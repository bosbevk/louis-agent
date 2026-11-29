using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Llm.Providers;

namespace LouisAgent.Core.OpenAi.Tests;

/// <summary>F140.1, step 5: <c>OpenAi()</c> names any server that speaks OpenAI's chat API as a provider.</summary>
public class OpenAiPartTests
{
    /// <summary>The builder's services hold the OpenAI-compatible provider, and only it.</summary>
    [Test]
    public void OpenAi_IsTheProviderTheServicesHold() =>
        Assert.That(new LouisAgentBuilder().OpenAi().BuildServices().Providers,
            Is.EqualTo(new ILlmProvider[] { OpenAiCompatibleProvider.Instance }));
}
