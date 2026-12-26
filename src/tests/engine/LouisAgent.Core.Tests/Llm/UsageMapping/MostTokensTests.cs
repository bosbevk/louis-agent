using System.Text;
using System.Text.Json;
using LouisAgent.Core.Llm.Providers;
using LouisAgent.Core.Llm.UsageMapping;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Llm.UsageMapping;

/// <summary>
/// The most tokens a request can have used: the prompt as the provider counted it, or no more than its bytes, and the
/// whole reply it was allowed.
/// </summary>
public class MostTokensTests
{
    /// <summary>One short question.</summary>
    private static readonly ChatMessage[] Question = [new(ChatRole.User, "hi")];

    /// <summary>The reply counts at the longest the request allowed.</summary>
    [Test]
    public void TheReply_CountsAtTheLongestTheRequestAllowed()
    {
        var options = new ChatOptions { MaxOutputTokens = 1_234 };

        Assert.That(MostTokens.Of(Question, options, prompt: null).Output, Is.EqualTo(1_234));
    }

    /// <summary>A request that sets no limit has the one every provider's client is built with.</summary>
    [Test]
    public void ARequestWithNoLimit_HasTheProvidersOwn()
    {
        Assert.That(MostTokens.Of(Question, options: null, prompt: null).Output, Is.EqualTo(LlmLimits.MaxOutputTokens));
    }

    /// <summary>A prompt the provider counted keeps those counts, kind by kind.</summary>
    [Test]
    public void ACountedPrompt_KeepsItsCounts()
    {
        var counted = new UsageTokens(10, 248, 5_000, null, null, CacheWrite1h: 100);
        var options = new ChatOptions { MaxOutputTokens = 900 };

        Assert.That(MostTokens.Of(Question, options, counted), Is.EqualTo(counted with { Output = 900 }));
    }

    /// <summary>
    /// A prompt nobody counted is at least every byte of what was sent, a token being one byte or more: the messages,
    /// a call and its result, the instructions and the tools. Which part was cached stays unsaid.
    /// </summary>
    [Test]
    public void AnUncountedPrompt_IsAtLeastEveryByteSent()
    {
        const string words = "Môre, wat kos dit? 你好";
        const string schema = """{"type":"object","properties":{"path":{"type":"string"}}}""";
        var call = new FunctionCallContent("c1", "ReadPage", new Dictionary<string, object?> { ["path"] = words });
        ChatMessage[] messages =
        [
            new(ChatRole.System, words), new(ChatRole.User, words), new(ChatRole.Assistant, [call]),
            new(ChatRole.Tool, [new FunctionResultContent("c1", words)]),
        ];
        var tool = AIFunctionFactory.CreateDeclaration("ReadPage", words, JsonDocument.Parse(schema).RootElement);
        var options = new ChatOptions
        {
            Instructions = words,
            Tools = [tool],
        };

        var most = MostTokens.Of(messages, options, prompt: null);

        int sent = 6 * Encoding.UTF8.GetByteCount(words) + Encoding.UTF8.GetByteCount(schema);
        Assert.Multiple(() =>
        {
            Assert.That(most.Input, Is.GreaterThanOrEqualTo(sent));
            Assert.That(most.Input, Is.LessThan(sent + 600), "the bytes sent, not a guess far above them");
            Assert.That((most.CacheRead, most.CacheWrite), Is.EqualTo(((long?)null, (long?)null)));
        });
    }
}
