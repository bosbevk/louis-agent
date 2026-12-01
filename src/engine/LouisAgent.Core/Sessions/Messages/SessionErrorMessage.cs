using LouisAgent.Composition.Messages;
using LouisAgent.Core.Sessions.Messages.Holes;
using System.ComponentModel;

namespace LouisAgent.Core.Sessions.Messages;

/// <summary>Exception texts for the sessions area: what is wrong and how to fix it.</summary>
public enum SessionErrorMessage
{
    [Description("Unknown Agent:WebReplay '{Value}'. Use {Supported}.")]
    [Holes(typeof(UnknownWebReplayHoles))]
    UnknownWebReplay,

    [Description("""
                 Web replay mode '{Mode}' needs the recorded trial to use (SessionReplay.Of); the API resolves it when a session opens.
                 """)]
    [Holes(typeof(NeedsTrialHoles))]
    NeedsTrial,

    [Description("'{Name}' would sit outside the replay folder: trial files are named only by TrialFileName.")]
    [Holes(typeof(OutsideFolderHoles))]
    OutsideFolder,
}
