using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Orchestrator.Messages.Holes.Startup;
using LouisAgent.Orchestrator.Messages.Holes.State;

namespace LouisAgent.Orchestrator.Messages;

/// <summary>The orchestrator's exception messages.</summary>
public enum OrchestratorErrorMessage
{
    [Description("No runbooks for '{Service}': {Directory} does not exist.")]
    [Holes(typeof(NoRunbooksHoles))]
    NoRunbooks,

    [Description("Orchestrator:ServiceRoot is required: the service's git repository.")]
    ServiceRootRequired,

    [Description("""
        Orchestrator:ReplayErrorsDirectory is required: a folder the runner can write for a replay's errors, apart from the state folder, where the orchestrator writes its records as root.
        """)]
    ReplayErrorsDirectoryRequired,

    [Description("""
        The state folder {Folder} may be written by {Runner}, or that couldn't be ruled out, and the orchestrator writes its records there as root. Give it to root and take the runner's write away (chown -hR root: and chmod go-w on the volume), then start again.
        """)]
    [Holes(typeof(StateFolderWritableHoles))]
    StateFolderWritable,

    [Description("""
        The state folder {Folder} holds links, which root would write through to wherever they lead: {Links}. Remove them (find {Folder} -type l -print -delete), give the folder to root (chown -R root: and chmod -R go-w), then start again.
        """)]
    [Holes(typeof(StateFolderLinksHoles))]
    StateFolderLinks,

    [Description("""
        The state folder {Folder} is itself a link, which root would write through to wherever it leads. Point the setting at a real folder, or put the folder the link leads to in its place, give it to root (chown -R root: and chmod -R go-w), then start again.
        """)]
    [Holes(typeof(StateFolderIsALinkHoles))]
    StateFolderIsALink,
}
