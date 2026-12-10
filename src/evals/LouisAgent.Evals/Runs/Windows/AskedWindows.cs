using LouisAgent.Evals.Files.Windows;
using LouisAgent.Evals.Runs.Stops;
using LouisAgent.Evals.Sessions;
using LouisAgent.SessionStream;

namespace LouisAgent.Evals.Runs.Windows;

/// <summary>
/// The windows of the agents a conversation's agent asked, each the session that agent answered on, so the person
/// can write in one between turns as a visitor writes in a business's window on its demo page.
/// </summary>
/// <param name="sessions">The sessions API the agents answer over.</param>
internal sealed class AskedWindows(SessionClient sessions)
{
    /// <summary>The session each asked agent answered on, by its address as the stream names it.</summary>
    private readonly Dictionary<string, string> _sessions = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Keeps the session each asked agent answered on, from a turn's events; a later one wins, since an agent whose
    /// session ended is asked again on a new one.
    /// </summary>
    public void Learn(IEnumerable<SessionEvent> events)
    {
        foreach (var asked in events.OfType<SubSessionStreamed>())
        {
            if (asked is { Agent: { } agent, Inner: MessageStarted { SessionId: { } session } })
                _sessions[agent] = session;
        }
    }

    /// <summary>
    /// Sends what the person wrote to the asked agent's session, and reads its answer whole; a window no turn asked
    /// stops the play.
    /// </summary>
    public async Task WriteAsync(WindowMessage window, CancellationToken cancellationToken)
    {
        string agent = window.Agent.ToString();
        if (!_sessions.TryGetValue(agent, out string? session)) throw new WindowNotAskedException(agent);

        var events = new List<SessionEvent>();
        await foreach (var streamEvent in sessions.SendAsync(session, window.Message, null, cancellationToken))
            events.Add(streamEvent);
        // What stops a turn stops the window's answer too: it is part of the same play.
        RunStops.ThrowIfStopped(events);
    }
}
