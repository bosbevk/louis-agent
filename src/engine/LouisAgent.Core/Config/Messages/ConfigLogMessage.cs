using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config.Messages.Holes;
using LouisAgent.Core.Config.Messages.Holes.Agent;

namespace LouisAgent.Core.Config.Messages;

/// <summary>Log lines for the settings, written to the console and the run file.</summary>
public enum ConfigLogMessage
{
    [Description("Agent:WorkspaceRoot not set, using the repository's root: {Path}")]
    [Holes(typeof(WorkspaceRootFromRepositoryHoles))]
    WorkspaceRootFromRepository,

    [Description("Agent:WorkspaceRoot not set, using the current folder: {Path}")]
    [Holes(typeof(WorkspaceRootFromCurrentDirectoryHoles))]
    WorkspaceRootFromCurrentDirectory,
}
