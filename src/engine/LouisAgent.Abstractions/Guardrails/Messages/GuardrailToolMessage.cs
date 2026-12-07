using System.ComponentModel;
using LouisAgent.Abstractions.Guardrails.Messages.Holes;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Abstractions.Guardrails.Messages;
// Each member is named for what happened, and its [Description] is the text, with named holes filled by
// MessageText.Format from the record its [Holes] names.

/// <summary>Strings for the guardrails, returned to the model: what went wrong and what to do instead.</summary>
public enum GuardrailToolMessage
{
    [Description("refusing to fetch {Host}: local addresses are not allowed.")]
    FetchLocalAddress,

    [Description("could not resolve {Host}")]
    FetchUnresolvable,

    [Description("refusing to fetch {Host}: it resolves to a private or local address ({Address}).")]
    FetchPrivateAddress,

    [Description("refusing to connect to {Host}: private or local address.")]
    ConnectPrivateAddress,

    [Description("Workspace paths must be relative.")]
    PathNotRelative,

    [Description("Path must stay inside the workspace.")]
    PathOutsideWorkspace,

    [Description("Workspace paths cannot traverse symbolic links.")]
    PathThroughSymbolicLink,

    [Description("""
                 <outside-text kind="{Kind}" name="{Name}" boundary="{Boundary}">
                 {Text}
                 </outside-text boundary="{Boundary}">
                 """)]
    [Holes(typeof(OutsideTextFramedHoles))]
    OutsideTextFramed,
}
