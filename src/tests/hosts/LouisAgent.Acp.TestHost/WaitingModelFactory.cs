using LouisAgent.Core.Config;
using LouisAgent.Core.Llm;
using Microsoft.Extensions.AI;

namespace LouisAgent.Acp.TestHost;

/// <summary>Hands the engine the model that waits for the stop, whatever the settings say.</summary>
public sealed class WaitingModelFactory : ILlmClientFactory
{
    /// <summary>The model that waits until the stop cancels it.</summary>
    public IChatClient Create(LlmOptions options) => new ModelThatWaitsForTheStop();
}
