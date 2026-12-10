namespace LouisAgent.Core.Sessions.Replay.Store;

/// <summary>
/// Which seam an answer belongs to: written to the files as its snake_case name, never a number (ADR 0024).
/// </summary>
public enum ReplayKind
{
    Visit,
    Search,
    Fetch,
    Clock,
    Model,
    Tool,

    /// <summary>The notes a turn was told about the agents it asked, whose work moved on without it.</summary>
    AskedWork,
}
