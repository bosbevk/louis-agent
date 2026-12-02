using System.ComponentModel;

namespace LouisAgent.Abstractions.Messages;

/// <summary>What a screen says for itself (ADR 0009), for a person, never the model.</summary>
public enum ScreenMessage
{
    [Description("This screen doesn't offer that.")]
    NotOffered
}
