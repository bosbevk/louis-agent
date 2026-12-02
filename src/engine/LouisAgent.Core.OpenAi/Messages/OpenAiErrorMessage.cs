using System.ComponentModel;

namespace LouisAgent.Core.OpenAi.Messages;

/// <summary>Exception texts for the OpenAI-compatible provider: what setting is missing and how to fix it.</summary>
public enum OpenAiErrorMessage
{
    [Description("""
                 The profile's Endpoint (Llm:Profiles:<profile>:Endpoint) is required for provider 'openai-compatible'.
                 """)]
    EndpointRequired,
}
