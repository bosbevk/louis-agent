namespace LouisAgent.Api.Evals;

/// <summary>
/// What a run's work is handed: the signal it plays under, which the host's shutdown and a person's stop both cancel;
/// the person's own, so the work can tell a stop, which it keeps as stopped, from a shutdown, which it leaves as it
/// was; and the step that keeps its end and frees the desk at once.
/// </summary>
/// <param name="Playing">The token the run plays under: cancelled by a shutdown or a stop.</param>
/// <param name="Stopped">Cancelled only when a person stopped the run.</param>
/// <seealso href="https://learn.microsoft.com/en-us/dotnet/standard/threading/cancellation-in-managed-threads">Cancellation in managed threads</seealso>
public sealed record RunSignals(CancellationToken Playing, CancellationToken Stopped)
{
    /// <summary>
    /// Keeps the run's end, finished, stopped or unable to finish, and frees the desk in the same step, so whoever
    /// reads the run as ended can start the next one at once. With no desk, it only keeps the end.
    /// </summary>
    public Action<Action> End { get; init; } = keepTheEnd => keepTheEnd();
}
