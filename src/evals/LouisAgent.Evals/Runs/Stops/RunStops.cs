using LouisAgent.Evals.Transcripts;
using LouisAgent.SessionStream;

namespace LouisAgent.Evals.Runs.Stops;

/// <summary>
/// The errors in a stream that stop the whole run rather than fail one turn: each would end every ask after it the
/// same way, or is the harness failing, not the agent.
/// </summary>
internal static class RunStops
{
    /// <summary>Stops the run on the first error here that stops it; any other error is the turn's.</summary>
    public static void ThrowIfStopped(IReadOnlyList<SessionEvent> events)
    {
        var errors = events.OfType<ErrorReported>().ToList();

        // A recording that no longer answers is the harness failing, not the agent.
        var miss = errors.FirstOrDefault(error => error.Kind == StreamErrorKind.ReplayMiss);
        if (miss is not null) throw new RecordingOutOfDateException(TurnTranscripts.MessageOf(miss) ?? "");
        // The model's account at its limit.
        var limit = errors.FirstOrDefault(error => error.Kind == StreamErrorKind.AccountLimit);
        if (limit is not null) throw new AccountLimitReachedException(TurnTranscripts.MessageOf(limit) ?? "");
        // One of the site's budgets. One that asks to go on stops it too, since a run's chats are the owner's own and
        // nothing goes on by itself.
        var budget = errors.FirstOrDefault(error => error.Kind is StreamErrorKind.Budget or StreamErrorKind.BudgetAsk);
        if (budget is not null) throw new AgentBudgetReachedException(TurnTranscripts.MessageOf(budget) ?? "");
    }
}
