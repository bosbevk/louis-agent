using LouisAgent.Core.Config;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Ollama.Tests;

/// <summary>
/// Ollama lets a thinking model think unless told not to, so a request that asks for no reasoning is sent as thinking
/// off, and one that asks for an effort keeps it.
/// </summary>
public class ExplicitThinkingChatClientTests
{
    /// <summary>A model that answers "ok" and keeps every request it was sent.</summary>
    private static FakeChatClient Model() =>
        new(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok")));

    /// <summary>The reasoning effort the model was sent with its last request.</summary>
    private static ReasoningEffort? SentEffort(FakeChatClient model) => model.Requests[^1].Options?.Reasoning?.Effort;

    /// <summary>A request with no reasoning asked for goes to Ollama with thinking switched off.</summary>
    [Test]
    public async Task ARequestWithNoReasoning_IsSentWithThinkingOff()
    {
        var model = Model();
        var client = new ExplicitThinkingChatClient(model);

        await client.GetResponseAsync("hello", new ChatOptions());

        Assert.That(SentEffort(model), Is.EqualTo(ReasoningEffort.None));
    }

    /// <summary>A request with no options at all is sent with thinking off too.</summary>
    [Test]
    public async Task ARequestWithNoOptions_IsSentWithThinkingOff()
    {
        var model = Model();
        var client = new ExplicitThinkingChatClient(model);

        await client.GetResponseAsync("hello");

        Assert.That(SentEffort(model), Is.EqualTo(ReasoningEffort.None));
    }

    /// <summary>A request that asks for an effort keeps it, so thinking that is on stays on.</summary>
    [Test]
    public async Task ARequestThatAsksForAnEffort_KeepsIt()
    {
        var model = Model();
        var client = new ExplicitThinkingChatClient(model);
        var lowEffort = new ReasoningOptions { Effort = ReasoningEffort.Low };
        var asked = new ChatOptions { Reasoning = lowEffort };

        await client.GetResponseAsync("hello", asked);

        Assert.That(SentEffort(model), Is.EqualTo(ReasoningEffort.Low));
    }

    /// <summary>A streamed request with no reasoning is sent with thinking off as well.</summary>
    [Test]
    public async Task AStreamedRequestWithNoReasoning_IsSentWithThinkingOff()
    {
        var model = Model();
        var client = new ExplicitThinkingChatClient(model);

        await foreach (var _ in client.GetStreamingResponseAsync("hello", new ChatOptions()))
        {
        }

        Assert.That(SentEffort(model), Is.EqualTo(ReasoningEffort.None));
    }

    /// <summary>The provider's client sends every request through it.</summary>
    [Test]
    public void TheProvidersClient_SendsThroughIt()
    {
        var options = new LlmOptions
        {
            Provider = LlmOptions.Ollama,
            Model = "m"
        };

        using var client = OllamaProvider.Instance.Create(options);

        Assert.That(client.GetService<ExplicitThinkingChatClient>(), Is.Not.Null);
    }
}
