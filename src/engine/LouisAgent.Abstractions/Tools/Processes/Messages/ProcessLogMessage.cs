using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools.Processes.Messages.Holes;

namespace LouisAgent.Abstractions.Tools.Processes.Messages;

/// <summary>
/// Log lines about the programs the tools start. None holds a program's arguments or what it printed, since either may
/// hold a secret.
/// </summary>
public enum ProcessLogMessage
{
    [Description("{Program}, process {ProcessId}, was stopped, but it or a program it started may still be running")]
    [Holes(typeof(ProgramMayStillRunHoles))]
    ProgramMayStillRun
}
