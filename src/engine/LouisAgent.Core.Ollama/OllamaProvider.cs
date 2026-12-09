using System.Net.Http.Headers;
using LouisAgent.Core.Config;
using LouisAgent.Core.Llm.Providers;
using Microsoft.Extensions.AI;
using OllamaSharp;

namespace LouisAgent.Core.Ollama;

/// <summary>
/// A model through Ollama, on this machine or in its cloud: the client at the profile's <c>Endpoint</c>, else
/// Ollama's own port here, waiting as long as the profile's <c>Timeout</c>. It reports usage in the standard fields
/// and has no prompt cache.
/// </summary>
/// <remarks>
/// The Ollama Strategy for core's <see cref="ILlmProvider"/> (ADR 0003), in its own library (ADR 0092).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0003-provider-strategies.md">ADR 0003: provider strategies</seealso>
public sealed class OllamaProvider : ILlmProvider
{
    /// <summary>The one instance: it holds nothing of its own.</summary>
    public static readonly OllamaProvider Instance = new();

    /// <summary>Only <see cref="Instance"/>: there is nothing to make twice.</summary>
    private OllamaProvider()
    {
    }

    /// <summary>The word a profile names this provider by.</summary>
    public string Name => LlmOptions.Ollama;

    /// <summary>The profile's model, through Ollama's own client, told on every request whether to think.</summary>
    public IChatClient Create(LlmOptions options) =>
        new ExplicitThinkingChatClient(new OllamaApiClient(CreateHttpClient(options), options.Model));

    /// <summary>
    /// The HTTP client Ollama's talks through: the endpoint named, else localhost, and the profile's long wait. A
    /// profile with a key, as Ollama's cloud at <c>https://ollama.com</c> needs, sends it as a bearer token.
    /// </summary>
    public static HttpClient CreateHttpClient(LlmOptions options)
    {
        var http = new HttpClient
        {
            BaseAddress =
                new Uri(string.IsNullOrWhiteSpace(options.Endpoint) ? "http://localhost:11434" : options.Endpoint),
            Timeout = options.Timeout,
        };

        // A local Ollama asks for no key; the cloud refuses a call without one.
        if (!string.IsNullOrWhiteSpace(options.ApiKey))
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(BearerScheme, options.ApiKey);
        return http;
    }

    /// <summary>The scheme Ollama's cloud reads its key under.</summary>
    private const string BearerScheme = "Bearer";
}
