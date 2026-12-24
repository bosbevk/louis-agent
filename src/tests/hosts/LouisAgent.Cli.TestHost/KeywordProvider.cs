using LouisAgent.Cli.TestHost.News;
using LouisAgent.Core.Config;
using LouisAgent.Core.Llm.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli.TestHost;

/// <summary>Hands the host the model that answers by your last word.</summary>
/// <param name="news">The gate the model opens for two of the words.</param>
public sealed class KeywordProvider(GateNews news) : ILlmProvider
{
    /// <summary>The name the program's settings pick it by.</summary>
    public string Name => "keyword";

    /// <summary>The model, by the name its settings give it.</summary>
    public IChatClient Create(LlmOptions options) => new KeywordModel(options.Model) { News = news };
}
