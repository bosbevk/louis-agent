using LouisAgent.Core.Config;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Llm.Caching;
using LouisAgent.Core.Llm.UsageMapping;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Ollama.Tests;

/// <summary>
/// The Ollama provider, a library on core: it waits as long as its profile says, by default longer than
/// HttpClient's 100 seconds, which cancelled replies a local model was still writing; the endpoint named or
/// localhost; the standard usage mapper and no cache.
/// </summary>
public class OllamaProviderTests
{
    /// <summary>A profile on Ollama, at the endpoint given.</summary>
    private static LlmOptions Options(string? endpoint = null) =>
        new()
        {
            Provider = LlmOptions.Ollama,
            Model = "m",
            Endpoint = endpoint
        };

    /// <summary>By default the client waits longer than HttpClient's own 100 seconds.</summary>
    [Test]
    public void TheHttpClient_WaitsLongerThanTheDefault100Seconds()
    {
        using var http = OllamaProvider.CreateHttpClient(Options());

        Assert.That(http.Timeout, Is.GreaterThan(TimeSpan.FromSeconds(100)));
    }

    /// <summary>The client waits as long as its profile says.</summary>
    [Test]
    public void TheHttpClient_WaitsAsLongAsTheProfileSays()
    {
        var options = Options();
        options.Timeout = TimeSpan.FromMinutes(3);

        using var http = OllamaProvider.CreateHttpClient(options);

        Assert.That(http.Timeout, Is.EqualTo(TimeSpan.FromMinutes(3)));
    }

    /// <summary>The client talks to the endpoint named, else Ollama's own port on this machine.</summary>
    [TestCase(null, "http://localhost:11434/")]
    [TestCase("http://host.docker.internal:11434", "http://host.docker.internal:11434/")]
    public void TheHttpClient_TalksToTheEndpoint_OrLocalhost(string? endpoint, string expected)
    {
        using var http = OllamaProvider.CreateHttpClient(Options(endpoint));

        Assert.That(http.BaseAddress, Is.EqualTo(new Uri(expected)));
    }

    /// <summary>A profile with a key, such as Ollama's cloud, sends it as a bearer token on every call.</summary>
    [Test]
    public void AProfileWithAKey_SendsItAsABearerToken()
    {
        var options = Options("https://ollama.com");
        options.ApiKey = "the-key";

        using var http = OllamaProvider.CreateHttpClient(options);

        Assert.That(http.DefaultRequestHeaders.Authorization?.ToString(), Is.EqualTo("Bearer the-key"));
    }

    /// <summary>A local Ollama has no key, so no authorization is sent.</summary>
    [Test]
    public void AProfileWithNoKey_SendsNoAuthorization()
    {
        using var http = OllamaProvider.CreateHttpClient(Options());

        Assert.That(http.DefaultRequestHeaders.Authorization, Is.Null);
    }

    /// <summary>It answers to its word, reads usage the standard way, and marks no cache.</summary>
    [Test]
    public void ItIsNamedForTheSetting_WithTheStandardMapper_AndNoCache()
    {
        var factory = new LlmClientFactory([OllamaProvider.Instance]);

        Assert.Multiple(() =>
        {
            Assert.That(OllamaProvider.Instance.Name, Is.EqualTo("ollama"));
            Assert.That(factory.CreateUsageMapper(Options()), Is.TypeOf<StandardUsageMapper>());
            Assert.That(factory.CreatePromptCaching(Options()), Is.SameAs(NoPromptCaching.Instance));
            Assert.That(factory.Create(Options()).GetService<PromptCachingChatClient>(), Is.Not.Null);
        });
    }
}
