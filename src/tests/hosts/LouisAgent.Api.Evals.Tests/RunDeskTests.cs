using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Models;
using Microsoft.Extensions.Logging.Abstractions;

namespace LouisAgent.Api.Evals.Tests;

/// <summary>
/// The desk knows the one run that is going, so a stored run that still says running and isn't that one was cut
/// off by a restart, and reads as could not finish with no clean-up job.
/// </summary>
public class RunDeskTests
{
    private static readonly DateTimeOffset Started = new(2026, 11, 23, 4, 30, 12, TimeSpan.Zero);
    private static readonly ResolvedModel OnHaiku = new("anthropic", "claude-haiku-5-5", "medium");

    /// <summary>A stored run that says running, while the desk runs nothing, reads as could not finish.</summary>
    [Test]
    public void AStoredRunningRun_ThatIsntTheDesksOwn_ReadsAsCouldNotFinish()
    {
        var desk = new RunDesk(NullLogger<RunDesk>.Instance);
        var stored = new EvalRun("20261123-043012-greets", "greets", "an-eval-agent", OnHaiku, OnHaiku, RunKind.Live,
            1, Started, []);

        var read = desk.ReadRun(() => stored)!;

        Assert.That(read.Status, Is.EqualTo(RunStatus.CouldNotFinish));
        Assert.That(read.StoppedBecause, Is.Not.Empty);
    }

    /// <summary>A run that ended reads as it is.</summary>
    [Test]
    public void AnEndedRun_ReadsAsItIs()
    {
        var desk = new RunDesk(NullLogger<RunDesk>.Instance);
        var stored = new EvalRun("20261123-043012-greets", "greets", "an-eval-agent", OnHaiku, OnHaiku, RunKind.Live,
            1, Started, [])
        {
            Status = RunStatus.Finished
        };

        Assert.That(desk.ReadRun(() => stored), Is.SameAs(stored));
    }

    /// <summary>
    /// A run going here but not yet saved reads as itself by its id, from the same step as the store's read, so a read
    /// never answers one run's id with another run that took the desk in between; another id reads as none.
    /// </summary>
    [Test]
    public async Task ARunGoingButNotYetKept_ReadsAsItself_AndOnlyByItsId()
    {
        using var desk = await StartedDeskAsync();
        var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        desk.TryStart(Run(), signals => WaitAsync(signals, cancelled));
        await Until(() => desk.Current is not null);

        var going = desk.ReadRunOrGoing(Run().Id, () => null);
        var other = desk.ReadRunOrGoing("20261123-050000-greets", () => null);
        desk.TryStop(Run().Id);

        Assert.Multiple(() =>
        {
            Assert.That(going?.Id, Is.EqualTo(Run().Id));
            Assert.That(going?.Status, Is.EqualTo(RunStatus.Running));
            Assert.That(other, Is.Null);
        });
    }

    /// <summary>Stopping the going run by its id cancels its work, and says it did.</summary>
    [Test]
    public async Task TryStop_WithTheGoingRunsId_CancelsItsWork()
    {
        using var desk = await StartedDeskAsync();
        var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        desk.TryStart(Run(), signals => WaitAsync(signals, cancelled));
        await Until(() => desk.Current is not null);

        bool stopped = desk.TryStop(Run().Id);

        Assert.That(stopped, Is.True);
        Assert.That(await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5)), Is.True, "the person's own signal");
    }

    /// <summary>Another id stops nothing, and the work goes on; with nothing going there is nothing to stop.</summary>
    [Test]
    public async Task TryStop_WithAnotherId_OrNothingGoing_StopsNothing()
    {
        using var desk = await StartedDeskAsync();
        Assert.That(desk.TryStop(Run().Id), Is.False, "nothing going");
        var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        desk.TryStart(Run(), signals => WaitAsync(signals, cancelled));
        await Until(() => desk.Current is not null);

        Assert.That(desk.TryStop("20261123-043013-greets"), Is.False);
        Assert.That(cancelled.Task.IsCompleted, Is.False, "the work goes on");
        desk.TryStop(Run().Id);
    }

    /// <summary>After a stopped run's work ends, the slot is free for the next run.</summary>
    [Test]
    public async Task AfterAStoppedRun_TheSlotIsFree()
    {
        using var desk = await StartedDeskAsync();
        var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        desk.TryStart(Run(), signals => WaitAsync(signals, cancelled));
        await Until(() => desk.Current is not null);

        desk.TryStop(Run().Id);
        await Until(() => desk.Current is null);

        Assert.That(desk.TryStart(Run() with { Id = "20261123-050000-greets" }, _ => Task.CompletedTask), Is.True);
    }

    /// <summary>
    /// A run's end is kept and the desk freed as one step: while the last save is still being written, a new start
    /// waits, so nobody can read the run as ended and still find the desk taken; once it is written, the start goes.
    /// </summary>
    [Test]
    public async Task WhileARunsEndIsKept_ANewStartWaits_ThenGoes()
    {
        using var desk = await StartedDeskAsync();
        var saving = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var saved = new ManualResetEventSlim();
        desk.TryStart(Run(), signals =>
        {
            signals.End(() =>
            {
                saving.SetResult();
                saved.Wait(TimeSpan.FromSeconds(10));
            });
            return Task.CompletedTask;
        });
        await saving.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var next = Task.Run(() => desk.TryStart(Run() with { Id = "20261123-050000-greets" }, _ => Task.CompletedTask));
        bool startedWhileSaving = await Task.WhenAny(next, Task.Delay(200)) == next;
        saved.Set();

        Assert.Multiple(async () =>
        {
            Assert.That(startedWhileSaving, Is.False, "a start got in while the run's end was being kept");
            Assert.That(await next.WaitAsync(TimeSpan.FromSeconds(5)), Is.True, "the desk wasn't freed with the end");
        });
    }

    /// <summary>
    /// A read that comes while a run's end is kept waits for it, and reads the end: never the run as it was before,
    /// judged against a desk already freed, which would say it was cut off.
    /// </summary>
    [Test]
    public async Task WhileARunsEndIsKept_AReadWaits_ThenReadsTheEnd()
    {
        using var desk = await StartedDeskAsync();
        var inTheFile = Run();
        var saving = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var saved = new ManualResetEventSlim();
        desk.TryStart(Run(), signals =>
        {
            signals.End(() =>
            {
                saving.SetResult();
                saved.Wait(TimeSpan.FromSeconds(10));
                inTheFile = Run() with { Status = RunStatus.Finished };
            });
            return Task.CompletedTask;
        });
        await saving.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var read = Task.Run(() => desk.ReadRun(() => inTheFile));
        bool readWhileSaving = await Task.WhenAny(read, Task.Delay(200)) == read;
        saved.Set();

        Assert.Multiple(async () =>
        {
            Assert.That(readWhileSaving, Is.False, "a read got in while the run's end was being kept");
            Assert.That((await read.WaitAsync(TimeSpan.FromSeconds(5)))!.Status, Is.EqualTo(RunStatus.Finished));
        });
    }

    /// <summary>
    /// An old run's own clean-up never frees the desk for a newer run: once the old one's end freed it and the next
    /// started, the old work finishing leaves the new run going.
    /// </summary>
    [Test]
    public async Task AnEndedRunsCleanUp_LeavesTheNextRunGoing()
    {
        using var desk = await StartedDeskAsync();
        var oldEnded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var oldGoesOn = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        desk.TryStart(Run(), async signals =>
        {
            signals.End(() => { });
            oldEnded.SetResult();
            await oldGoesOn.Task;
        });
        await oldEnded.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var next = Run() with { Id = "20261123-050000-greets" };
        var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        desk.TryStart(next, signals => WaitAsync(signals, cancelled));
        oldGoesOn.SetResult();
        await Until(() => desk.Current?.Id == next.Id);
        await Task.Delay(100);

        Assert.That(desk.Current?.Id, Is.EqualTo(next.Id));
        desk.TryStop(next.Id);
    }

    /// <summary>A desk started as the host starts it.</summary>
    private static async Task<RunDesk> StartedDeskAsync()
    {
        var desk = new RunDesk(NullLogger<RunDesk>.Instance);
        await desk.StartAsync(CancellationToken.None);
        return desk;
    }

    /// <summary>A run's work that waits until it is cancelled, and says whether the person's signal was.</summary>
    private static async Task WaitAsync(RunSignals signals, TaskCompletionSource<bool> cancelled)
    {
        try
        {
            await Task.Delay(Timeout.Infinite, signals.Playing);
        }
        catch (OperationCanceledException)
        {
            cancelled.SetResult(signals.Stopped.IsCancellationRequested);
            throw;
        }
    }

    /// <summary>Waits a little at a time until the condition holds, for at most five seconds.</summary>
    private static async Task Until(Func<bool> holds)
    {
        for (int tries = 0; tries < 250 && !holds(); tries++) await Task.Delay(20);
        Assert.That(holds(), Is.True, "the desk never got there");
    }

    /// <summary>A run of the test eval as it starts.</summary>
    private static EvalRun Run() =>
        new("20261123-043012-greets", "greets", "an-eval-agent", OnHaiku, OnHaiku, RunKind.Live, 1, Started, []);
}
