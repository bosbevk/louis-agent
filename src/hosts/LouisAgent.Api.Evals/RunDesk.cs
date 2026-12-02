using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Evals.Messages;
using LouisAgent.Api.Evals.Messages.Holes;
using LouisAgent.Api.Evals.Messages.Holes.Runs;
using LouisAgent.Evals.Contracts.Runs;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Api.Evals;

/// <summary>
/// Holds the one run that is going, and runs it in the background of the host after the request that started it
/// was answered. A second start while one goes is refused, and the host waits for the run when it shuts down.
/// </summary>
/// <remarks>
/// A hosted service (Microsoft's <c>BackgroundService</c>), the queued background tasks of its guidance cut to one
/// slot that refuses instead of waiting, chosen over the guidance's general queue and over a bare
/// <c>Task.Run</c> that nobody awaits. Taking the slot is one step under a lock, so two starts
/// at the same moment can't both win. A run's end is kept and the slot freed as one step under the same lock, and a
/// read takes it too, so whoever reads a run as ended can start the next at once. A run cut off by a shutdown stays
/// running in its file, and <see cref="ReadRun"/> says it could not finish, so no clean-up job is needed.
/// </remarks>
/// <param name="log">Where a run that failed is logged.</param>
/// <seealso href="https://learn.microsoft.com/aspnet/core/fundamentals/host/hosted-services">Background tasks with hosted services in ASP.NET Core</seealso>
public sealed class RunDesk(ILogger<RunDesk> log) : BackgroundService
{
    /// <summary>
    /// Guards the slot. It is held only around synchronous steps, each a small synchronous method, never across an
    /// await: work that must await while guarded would take a SemaphoreSlim of one instead.
    /// </summary>
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _handed = new(0, 1);
    private Going? _going;

    /// <summary>The run that is going, as it started, or none.</summary>
    public EvalRun? Current
    {
        get
        {
            lock (_gate) return _going?.Run;
        }
    }

    /// <summary>
    /// Stops the run going here when it has this id: its work's person's signal is cancelled, and the work keeps the
    /// run as stopped. False when no run, or another, is going.
    /// </summary>
    public bool TryStop(string id)
    {
        lock (_gate)
        {
            if (_going is not { } going || going.Run.Id != id) return false;
            // Cancelled under the lock, so the signal can't be let go between finding it and cancelling it; its
            // callbacks run apart, so none of them waits on this lock.
            _ = going.Stop.CancelAsync();
            return true;
        }
    }

    /// <summary>Takes the slot for this run and hands its work to the background, unless a run is going.</summary>
    public bool TryStart(EvalRun started, Func<RunSignals, Task> work)
    {
        lock (_gate)
        {
            if (_going is not null) return false;
            _going = new Going(started, work, new CancellationTokenSource());
        }

        _handed.Release();
        return true;
    }

    /// <summary>
    /// A kept run read as it really is, the store's read and the desk's word taken in one step under the gate, so a
    /// run's end being kept is read whole, never as the run before it judged against a desk already freed.
    /// </summary>
    public EvalRun? ReadRun(Func<EvalRun?> kept)
    {
        lock (_gate) return kept() is { } stored ? AsItIs(stored) : null;
    }

    /// <summary>
    /// The same, falling back to the run going here when the store has none yet, its first save still to come: the
    /// store's read, the run going and its id are taken in one step, so a read never answers one run's id with
    /// another that took the desk in between.
    /// </summary>
    public EvalRun? ReadRunOrGoing(string id, Func<EvalRun?> kept)
    {
        lock (_gate)
        {
            var found = kept() ?? (_going?.Run.Id == id ? _going.Run : null);
            return found is null ? null : AsItIs(found);
        }
    }

    /// <summary>Kept runs read as they really are, all in one step under the gate.</summary>
    public IReadOnlyList<EvalRun> ReadRuns(Func<IEnumerable<EvalRun>> kept)
    {
        lock (_gate) return [.. kept().Select(AsItIs)];
    }

    /// <summary>
    /// The stored run as it really is: one that says running and isn't the run going here was cut off, and could not
    /// finish. Asked under the gate only.
    /// </summary>
    private EvalRun AsItIs(EvalRun stored)
    {
        if (stored.Status != RunStatus.Running) return stored;
        if (_going?.Run.Id == stored.Id) return stored;

        return stored with
        {
            Status = RunStatus.CouldNotFinish,
            StoppedBecause = MessageText.Format(EvalsApiMessage.CutOff)
        };
    }

    /// <summary>Runs each run handed over, one at a time, until the host stops.</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await _handed.WaitAsync(stoppingToken);
            await RunAsync(_going!, stoppingToken);
        }
    }

    /// <summary>
    /// One run's work, awaited here so a failure is never lost: it is logged, and the slot is free again whatever
    /// happened. A shutdown's cancellation leaves the run in its file as it was.
    /// </summary>
    private async Task RunAsync(Going going, CancellationToken stoppingToken)
    {
        // The work plays under either signal: the host's shutdown or a person's stop, joined into one token.
        using var playing = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, going.Stop.Token);
        var signals = new RunSignals(playing.Token, going.Stop.Token) { End = keepTheEnd => End(going, keepTheEnd) };
        try
        {
            await going.Work(signals);
        }
        catch (Exception failed) when (failed is not OperationCanceledException || !playing.IsCancellationRequested)
        {
            var runFailed = new RunFailedHoles(going.Run.Id, failed.Message);
            log.Log(LogLevel.Error, EvalsApiMessage.RunFailed, runFailed, failed);
        }
        finally
        {
            Free(going);
            going.Stop.Dispose();
        }
    }

    /// <summary>
    /// Frees the desk whatever happened to the run, unless the run's end already freed it and the next run took it.
    /// </summary>
    private void Free(Going going)
    {
        lock (_gate)
        {
            if (ReferenceEquals(_going, going)) _going = null;
        }
    }

    /// <summary>
    /// Keeps a run's end and frees the desk in one step, under the lock a start takes too: a start that comes while
    /// the end is written waits for both, so nobody reads the run as ended and finds the desk still taken. Only this
    /// run's own end frees the desk.
    /// </summary>
    private void End(Going going, Action keepTheEnd)
    {
        lock (_gate)
        {
            keepTheEnd();
            if (ReferenceEquals(_going, going)) _going = null;
        }
    }

    /// <summary>The run that is going, and the work that plays it.</summary>
    private sealed record Going(EvalRun Run, Func<RunSignals, Task> Work, CancellationTokenSource Stop);
}
