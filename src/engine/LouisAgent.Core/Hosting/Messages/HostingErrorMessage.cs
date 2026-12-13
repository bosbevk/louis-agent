using LouisAgent.Core.Hosting.Messages.Holes;
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Hosting.Messages.Holes.Llms;
using LouisAgent.Core.Hosting.Messages.Holes.Pairs;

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
                 Agent:LookupLlms names '{Name}' for '{Role}', which is neither a profile in Llm:Profiles ({Available}) nor 'instance'.
                 """)]
    [Holes(typeof(LookupLlmUnknownHoles))]
    LookupLlmUnknown,

    [Description("""
                 Agent:LookupLlms:{Role} names the profile '{Name}', but Llm:Profile names none, so a lookup agent has no model pair to open on. Set Llm:Profile, or give '{Role}' only 'instance'.
                 """)]
    [Holes(typeof(LookupLlmNeedsProfileHoles))]
    LookupLlmNeedsProfile,

    [Description("Unknown LLM profile '{Name}'. Available: {Available}.")]
    [Holes(typeof(UnknownSessionLlmHoles))]
    UnknownSessionLlm,

    [Description("Unknown model pair '{Pair}'. Available: {Available}.")]
    [Holes(typeof(UnknownSessionPairHoles))]
    UnknownSessionPair,

    [Description("""
                 {Path} names the model and effort '{Pair}', which this host doesn't run, so an ask of that agent would be refused. Add a profile in Llm:Profiles with that alias and effort, or change the voice to one of this host's pairs: {Pairs}.
                 """)]
    [Holes(typeof(VoicePairNotHereHoles))]
    VoicePairNotHere,
}
