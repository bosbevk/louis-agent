using System.ComponentModel;

namespace LouisAgent.Abstractions.Guardrails.Messages;

/// <summary>Exception texts for the guardrails area: what is wrong and how to fix it.</summary>
public enum GuardrailErrorMessage
{
    [Description("Workspace root cannot be empty.")]
    WorkspaceRootEmpty,
}
