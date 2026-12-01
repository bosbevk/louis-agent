
using LouisAgent.Composition.Messages;
using LouisAgent.Core.Hosting.Messages.Holes;
using System.ComponentModel;

namespace LouisAgent.Core.Hosting.Messages;

/// <summary>Exception texts for the host and session area: what is wrong and how to fix it.</summary>
public enum HostingErrorMessage
{
    [Description("This host only exposes tools; it has no language model.")]
    ToolHostHasNoModel,

    [Description("No '{Tool}' tool in the toolsets {Toolsets}.")]
    [Holes(typeof(ToolNotInToolsetsHoles))]
    ToolNotInToolsets,

    [Description("""
        Agent:LookupLlms names '{Name}' for '{Role}', which is neither a profile in Agent:SessionLlmProfiles ({Available}) nor 'instance'.
        """)]
    LookupLlmUnknown,

    [Description("Unknown LLM profile '{Name}'. Available: {Available}.")]
    [Holes(typeof(UnknownSessionLlmHoles))]
    UnknownSessionLlm,

    [Description("LLM_SESSION_PROFILES names '{Name}', but {File} isn't there.")]
    SessionLlmFileMissing,

    [Description("'{Name}' isn't an LLM profile name: use lowercase letters, digits and dashes.")]
    SessionLlmNameInvalid,
}
