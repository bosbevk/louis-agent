using System.ComponentModel;

namespace LouisAgent.Core.Anthropic.Messages;

/// <summary>Exception texts for the Anthropic provider: what setting is missing and how to fix it.</summary>
public enum AnthropicErrorMessage
{
    [Description("""
                 The profile's ApiKey (Llm:Profiles:<profile>:ApiKey, a secret) is required for provider 'anthropic'.
                 """)]
    KeyRequired,
}
