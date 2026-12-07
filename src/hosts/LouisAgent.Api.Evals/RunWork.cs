using LouisAgent.Abstractions.Messages;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Files;
using LouisAgent.Evals.Grading;
using LouisAgent.Evals.Grading.Turns;
using LouisAgent.Api.Evals.Messages;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Usage.Budgets;
using LouisAgent.Evals.Runs;
using LouisAgent.Evals.Runs.Store;
using LouisAgent.Evals.Sessions;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Evals;

/// <summary>
/// The work of one run, as the desk runs it: the agent asked over the sessions API at the program's own address, or for
/// a re-grade no agent at all, the judge on its model, and the run kept in its file after every conversation. A run
/// that fails part way is kept as could not finish with the reason, and the failure goes on to the desk, which logs it.
/// </summary>
/// <param name="store">Where runs are kept.</param>
/// <param name="judgeModel">The model the judge marks criteria with.</param>
/// <param name="models">The agent's and the judge's models as resolved, which each run records.</param>
/// <param name="agentApi">A client of the API the agent is asked over, with its address and key.</param>
/// <param name="recordings">
/// Where a live play keeps the page its conversation names, beside the judge's answers, and a replay reads it back;
/// none when the host keeps no recordings.
/// </param>
/// <param name="clock">The time a run ends at.</param>
/// <param name="budgets">The site's budgets, which the judge's requests ask first; none asks nothing.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0134-an-eval-is-one-file-of-conversations.md">ADR 0134: an eval is one file of conversations</seealso>
public sealed class RunWork(
    RunStore store,
    IChatClient judgeModel,
    RunModels models,
    Func<HttpClient> agentApi,
    ReplayStore? recordings,
    TimeProvider clock,
    IBudgetCheck? budgets = null)
{
    /// <summary>Where this host keeps its runs.</summary>
    public RunStore Store => store;

    /// <summary>The models this host's runs are played and graded on.</summary>
    public RunModels Models => models;

    /// <summary>
    /// The work that plays this run of this eval file to its end; a replay with the live run it plays, whose flips it
    /// keeps where the agent answered the same.
    /// </summary>
    public Func<RunSignals, Task> For(EvalRun started, EvalFile file, EvalRun? replayed = null) =>
        signals => KeepAsync(started, signals, (kept, playing) => PlayAsync(started, file, replayed, kept, playing));

    /// <summary>
    /// The work that re-grades a kept run's answers against this eval file, asking no agent; it is kept,
    /// stopped and failed as a run is.
    /// </summary>
    public Func<RunSignals, Task> ForRegrade(EvalRun started, EvalRun graded, EvalFile file) =>
        signals => KeepAsync(started, signals, (kept, playing) =>
            new Regrader(new TurnGrader(new Judge(judgeModel)), clock, budgets)
                .RegradeAsync(started, graded, file, kept, playing));

    /// <summary>The run played over the sessions API, the agent asked at the program's own address.</summary>
    private async Task PlayAsync(EvalRun started, EvalFile file, EvalRun? replayed, Func<EvalRun, Task> kept,
        CancellationToken playing)
    {
        using var http = agentApi();
        // The page a conversation names is asked of the same API and kept with the judge's answers.
        var pages = new PageClient(http, recordings);
        var player = new ConversationPlayer(new SessionClient(http), pages, new Judge(judgeModel), clock, budgets);
        await new EvalRunner(player, clock).RunAsync(started, file, kept, replayed, playing);
    }

    /// <summary>
    /// A run's work, kept as it goes: as stopped when a person stopped it, as could not finish when something failed,
    /// and left as it was when the host shut down, so it then reads as cut off.
    /// </summary>
    /// <remarks>
    /// What ended the work is read from the signals, not from the kind of error. A stop or a shutdown doesn't
    /// always arrive as a cancellation: the answer's stream can break first, with an <see cref="IOException"/>, and
    /// which comes first is a race. So one catch per cause, the person's stop first, then the shutdown, then a real
    /// failure, each asking its signal (ADR 0051).
    /// </remarks>
    private async Task KeepAsync(EvalRun started, RunSignals signals,
        Func<Func<EvalRun, Task>, CancellationToken, Task> work)
    {
        // The run as last kept, so a failure keeps what was graded before it.
        var last = started;
        store.Save(started);
        try
        {
            await work(run =>
            {
                last = run;
                // A run's end, whatever it is, is kept through the desk's end step, which frees the desk with it.
                if (run.Status == RunStatus.Running) store.Save(run);
                else signals.End(() => store.Save(run));
                return Task.CompletedTask;
            }, signals.Playing);
        }
        catch (Exception) when (signals.Stopped.IsCancellationRequested)
        {
            // A person's stop is no failure, whatever the work died of: the run is kept as stopped with what was
            // graded before it.
            var stoppedByAPerson = last with
            {
                Status = RunStatus.Stopped,
                EndedAt = clock.GetUtcNow(),
                StoppedBecause = MessageText.Format(EvalsApiMessage.StoppedByAPerson)
            };
            signals.End(() => store.Save(stoppedByAPerson));
        }
        catch (Exception cut) when (cut is not OperationCanceledException && signals.Playing.IsCancellationRequested)
        {
            // The host is shutting down and the call died of it before the cancellation got there. Nothing is
            // written, so the run reads as cut off, and the desk is handed the cancellation it would have had.
            throw new OperationCanceledException(null, cut, signals.Playing);
        }
        catch (Exception failed) when (failed is not OperationCanceledException)
        {
            var stopped = last with
            {
                Status = RunStatus.CouldNotFinish,
                EndedAt = clock.GetUtcNow(),
                StoppedBecause = failed.Message
            };
            signals.End(() => store.Save(stopped));
            throw;
        }
    }
}
