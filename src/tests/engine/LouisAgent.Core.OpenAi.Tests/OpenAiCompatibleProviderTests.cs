using System.Text.Json;
using LouisAgent.Core.Config;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Llm.Caching;
using LouisAgent.Core.Llm.Providers;
using LouisAgent.Core.Llm.UsageMapping;
using LouisAgent.Testing.Otlp;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.OpenAi.Tests;

/// <summary>
/// The OpenAI-compatible provider, a library on core: it needs an endpoint and no key, reports usage in the standard
/// fields and marks no cache.
/// </summary>
public class OpenAiCompatibleProviderTests
{
    /// <summary>A profile on an OpenAI-compatible server, at the endpoint given.</summary>
    private static LlmOptions Options(string? endpoint = "http://localhost:1234/v1") =>
        new()
        {
            Provider = LlmOptions.OpenAiCompatible,
            Model = "m",
            Endpoint = endpoint
        };

    /// <summary>A profile with no endpoint is refused, saying which setting to give.</summary>
    [Test]
    public void WithoutAnEndpoint_ItRefuses()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            OpenAiCompatibleProvider.Instance.Create(Options(null)));

        Assert.That(ex!.Message, Does.Contain("Llm:Profiles:<profile>:Endpoint"));
    }

    /// <summary>An endpoint is enough: no key is needed.</summary>
    [Test]
    public void WithAnEndpointAndNoKey_ItBuilds() =>
        Assert.That(OpenAiCompatibleProvider.Instance.Create(Options()), Is.Not.Null);

    /// <summary>It answers to its word, reads usage the standard way, and marks no cache.</summary>
    [Test]
    public void ItIsNamedForTheSetting_WithTheStandardMapper_AndNoCache()
    {
        var factory = new LlmClientFactory([OpenAiCompatibleProvider.Instance]);

        Assert.Multiple(() =>
        {
            Assert.That(OpenAiCompatibleProvider.Instance.Name, Is.EqualTo("openai-compatible"));
            Assert.That(factory.CreateUsageMapper(Options()), Is.TypeOf<StandardUsageMapper>());
            Assert.That(factory.CreatePromptCaching(Options()), Is.SameAs(NoPromptCaching.Instance));
            Assert.That(factory.Create(Options()).GetService<PromptCachingChatClient>(), Is.Not.Null);
        });
    }

    /// <summary>
    /// A request that names no output limit is sent with the engine's own, as one asked without options is; a request
    /// that names one keeps it.
    /// </summary>
    [TestCase(false, TestName = "ARequestWithNoOutputLimit_IsSentTheEngines_InOnePiece")]
    [TestCase(true, TestName = "ARequestWithNoOutputLimit_IsSentTheEngines_Streamed")]
    public async Task ARequestWithNoOutputLimit_IsSentTheEngines(bool streamed)
    {
        // Any local address that keeps what it was sent will do: only the request is looked at here.
        using var server = new OtlpReceiver();
        using var client = OpenAiCompatibleProvider.Instance.Create(Options(server.Endpoint));

        foreach (var options in new[] { null, new ChatOptions(), new ChatOptions { MaxOutputTokens = 900 } })
            await SendAsync(client, options, streamed);

        Assert.That(server.Received.Select(request => LimitIn(request.Body)),
            Is.EqualTo(new int?[] { LlmLimits.MaxOutputTokens, LlmLimits.MaxOutputTokens, 900 }));
    }

    /// <summary>Sends one question; the server's answer is empty, so reading it may fail and says nothing here.</summary>
    private static async Task SendAsync(IChatClient client, ChatOptions? options, bool streamed)
    {
        try
        {
            if (streamed) await client.GetStreamingResponseAsync("hi", options).ToListAsync();
            else await client.GetResponseAsync("hi", options);
        }
        catch (Exception ex)
        {
            TestContext.Out.WriteLine($"The empty answer: {ex.GetType().Name}");
        }
    }

    /// <summary>The output limit a request's JSON names, or none.</summary>
    private static int? LimitIn(byte[] body)
    {
        using var request = JsonDocument.Parse(body);
        return request.RootElement.TryGetProperty("max_completion_tokens", out var limit) ? limit.GetInt32() : null;
    }
}
