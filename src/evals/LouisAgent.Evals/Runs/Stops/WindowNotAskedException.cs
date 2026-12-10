namespace LouisAgent.Evals.Runs.Stops;

/// <summary>
/// A conversation has the person write in an agent's window that no earlier turn asked, so there is no window to write
/// in. It is the file's mistake, not the agent's, so it stops the run.
/// </summary>
/// <param name="agent">The agent the conversation names.</param>
public sealed class WindowNotAskedException(string agent) : Exception(agent)
{
    /// <summary>The agent the conversation names.</summary>
    public string Agent => agent;
}
