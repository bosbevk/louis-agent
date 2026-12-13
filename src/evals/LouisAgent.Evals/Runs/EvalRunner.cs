using LouisAgent.Abstractions.Messages;
using LouisAgent.Choices;
using LouisAgent.Core.Llm.Failures;
using LouisAgent.Core.Llm.Replay;
using LouisAgent.Core.Usage.Budgets;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Files;
using LouisAgent.Evals.Grading;
using LouisAgent.Evals.Grading.Turns;
using LouisAgent.Evals.Messages;
using LouisAgent.Evals.Messages.Holes.Runs;
using LouisAgent.Evals.Messages.Holes.Stops;
using LouisAgent.Evals.Runs.Stops;
using LouisAgent.Evals.Sessions;

namespace LouisAgent.Evals.Runs;

/// <summary>
/// Runs an eval: plays every conversation in the file as many times as the run asks, keeps the run after each
/// conversation so its file is its progress, and ends it as finished. When the harness fails, it ends the run as
/// could not finish and says why, keeping what was graded before.
/// </summary>
/// <remarks>
/// The second half of the pipeline: the player knows the sessions API, the runner knows repeats and stopping. A
/// conversation passes only when all its repeats pass, chosen over at least one passing (Louis, 2026-11-22). The run
/// stops when the judge can't mark, chosen over a third kind of mark and over a retry (Louis, 2026-11-23), and when
/// the API refuses, since in both nothing was learnt about the agent, and a replay stops when its recording no
/// longer answers, the agent's or the judge's. Only those are caught: anything else is a bug and surfaces, and a
/// cancellation stays a cancellation.
/// </remarks>
/// <param name="player">What plays one conversation once.</param>
/// <param name="clock">The time a run ends at.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0134-an-eval-is-one-file-of-conversations.md">ADR 0134: an eval is one file of conversations</seealso>
public sealed class EvalRunner(ConversationPlayer player, TimeProvider clock)
{
    /// <summary>
    /// The run played to its end from how it started, each conversation in the file's order, handed to
    /// <paramref name="kept"/> after each one and as it ends. A replay is handed the live run it plays, whose flips
    /// it keeps where the agent answered the same; a live run is handed none.
    /// </summary>
    public async Task<EvalRun> RunAsync(
        EvalRun started, EvalFile file, Func<EvalRun, Task> kept, EvalRun? played = null,
        CancellationToken cancellationToken = default)
    {
        var graded = new List<ConversationRun>();
        foreach (var conversation in file.Conversations)
        {
            var playedNow = await PlayAsync(started, file, conversation, played, cancellationToken);
            // A page went with the conversation once one of its repeats was played.
            if ((conversation.Page is not null || conversation.GivenPage is not null) &&
                playedNow.Run.Repeats.Count > 0)
                started = started with { PageSent = true };
            if (playedNow.Run.Repeats.Count > 0) graded.Add(playedNow.Run);
            if (playedNow.StoppedBecause is { } reason)
                return await EndAsync(started, graded, RunStatus.CouldNotFinish, reason, kept);

            await kept(started with { Conversations = [.. graded] });
        }

        return await EndAsync(started, graded, RunStatus.Finished, null, kept);
    }

    /// <summary>
    /// One conversation played as many times as the run asks, each in a session of its own; when the harness fails,
    /// the repeats played so far, and why it stopped.
    /// </summary>
    private async Task<PlayedConversation> PlayAsync(
        EvalRun started, EvalFile file, Conversation conversation, EvalRun? played,
        CancellationToken cancellationToken)
    {
        var repeats = new List<RepeatRun>();
        var live = played?.Conversations.FirstOrDefault(kept => kept.Id == conversation.Id);
        try
        {
            for (int repeat = 1; repeat <= started.Repeats; repeat++)
            {
                var trial = new RunTrial(started.Id, conversation.Id, repeat, started.ReplayOf, started.AskedModel,
                    started.AskedEffort);
                var graded = await player.PlayAsync(file.Agent, conversation, trial, cancellationToken);
                // A replay keeps the live run's flips where the agent answered the same (F126.4).
                repeats.Add(MarkReuse.CarryFlips(graded, live?.FindRepeat(repeat)));
            }

            return new PlayedConversation(new ConversationRun(conversation.Id, started.Repeats, repeats), null);
        }
        catch (RecordingOutOfDateException outOfDate)
        {
            return Stopped(conversation, started, repeats, outOfDate.Message);
        }
        catch (JudgeFailedException failed) when (failed.InnerException is ModelReplayMissException miss)
        {
            return Stopped(conversation, started, repeats, miss.Message);
        }
        catch (AccountLimitReachedException limit)
        {
            return AtTheLimit(conversation, started, repeats, Whose.Agent, limit.Message);
        }
        catch (JudgeFailedException failed) when (failed.InnerException is AccountLimitException limit)
        {
            return AtTheLimit(conversation, started, repeats, Whose.Judge, limit.Message);
        }
        catch (AgentBudgetReachedException reached)
        {
            return AtABudget(conversation, started, repeats, Whose.Agent, reached.Message);
        }
        catch (JudgeFailedException failed) when (failed.InnerException is BudgetReachedException reached)
        {
            return AtABudget(conversation, started, repeats, Whose.Judge, reached.Message);
        }
        catch (JudgeFailedException failed)
        {
            var judgeFailed = new JudgeFailedHoles(failed.Message);
            return new PlayedConversation(new ConversationRun(conversation.Id, started.Repeats, repeats),
                MessageText.Format(RunMessage.JudgeFailed, judgeFailed));
        }
        catch (PageMissingException missing)
        {
            var notOnTheSite = new PageNotOnTheSiteHoles(missing.Address);
            return new PlayedConversation(new ConversationRun(conversation.Id, started.Repeats, repeats),
                MessageText.Format(RunMessage.PageNotOnTheSite, notOnTheSite));
        }
        catch (WindowNotAskedException notAsked)
        {
            var noWindow = new WindowNotAskedHoles(notAsked.Agent);
            return new PlayedConversation(new ConversationRun(conversation.Id, started.Repeats, repeats),
                MessageText.Format(RunMessage.WindowNotAsked, noWindow));
        }
        catch (SessionRefusedException refused)
        {
            var sessionRefused = new SessionRefusedHoles(refused.Reason);
            return new PlayedConversation(new ConversationRun(conversation.Id, started.Repeats, repeats),
                MessageText.Format(RunMessage.SessionRefused, sessionRefused));
        }
    }

    /// <summary>A replay stopped on a recording that no longer answers, with what changed.</summary>
    private static PlayedConversation Stopped(Conversation conversation, EvalRun started, List<RepeatRun> repeats,
        string changed)
    {
        var outOfDate = new RecordingOutOfDateHoles(changed);
        return new PlayedConversation(new ConversationRun(conversation.Id, started.Repeats, repeats),
            MessageText.Format(RunMessage.RecordingOutOfDate, outOfDate));
    }

    /// <summary>Whose model reached its account's limit, as the stop names it.</summary>
    private enum Whose
    {
        Agent,
        Judge
    }

    /// <summary>A conversation stopped at a model's account limit, with what was graded before it (F8).</summary>
    private static PlayedConversation AtTheLimit(Conversation conversation, EvalRun started, List<RepeatRun> repeats,
        Whose whose, string reason)
    {
        var reached = new AccountLimitReachedHoles(whose.Wire(), reason);
        return new PlayedConversation(new ConversationRun(conversation.Id, started.Repeats, repeats),
            MessageText.Format(RunMessage.AccountLimitReached, reached));
    }

    /// <summary>A conversation stopped at one of the site's budgets, with what was graded before it (F7.2).</summary>
    private static PlayedConversation AtABudget(Conversation conversation, EvalRun started, List<RepeatRun> repeats,
        Whose whose, string reason)
    {
        var reached = new BudgetReachedHoles(whose.Wire(), reason);
        return new PlayedConversation(new ConversationRun(conversation.Id, started.Repeats, repeats),
            MessageText.Format(RunMessage.BudgetReached, reached));
    }

    /// <summary>The run ended as it ended, at the clock's time, and kept once more.</summary>
    private async Task<EvalRun> EndAsync(EvalRun started, List<ConversationRun> graded, RunStatus status,
        string? stoppedBecause, Func<EvalRun, Task> kept)
    {
        var ended = started with
        {
            Conversations = [.. graded],
            Status = status,
            EndedAt = clock.GetUtcNow(),
            StoppedBecause = stoppedBecause
        };
        await kept(ended);
        return ended;
    }

    /// <summary>A conversation as far as it was played, and why it stopped when the harness failed.</summary>
    private sealed record PlayedConversation(ConversationRun Run, string? StoppedBecause);
}
