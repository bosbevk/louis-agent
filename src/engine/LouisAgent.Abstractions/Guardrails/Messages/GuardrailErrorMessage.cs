using System.ComponentModel;
using LouisAgent.Abstractions.Guardrails.Messages.Holes;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Abstractions.Guardrails.Messages;

/// <summary>Exception texts for the guardrails area: what is wrong and how to fix it.</summary>
public enum GuardrailErrorMessage
{
    [Description("Workspace root cannot be empty.")]
    WorkspaceRootEmpty,

    [Description("""
                 An outside text's source name holds only ASCII letters, digits and - _ . :, from 1 to {MaxLength} characters, so it can't break the frame's opening line; '{Name}' does not.
                 """)]
    [Holes(typeof(OutsideSourceNameRefusedHoles))]
    OutsideSourceNameRefused,
}
