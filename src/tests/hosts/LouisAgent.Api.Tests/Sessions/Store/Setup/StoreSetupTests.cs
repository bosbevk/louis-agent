using System.Threading.Channels;
using LouisAgent.Api.Sessions.Store.Setup;

namespace LouisAgent.Api.Tests.Sessions.Store.Setup;

/// <summary>
/// What a store needs made is made once for all its callers; a failed attempt reaches everyone who waited for it, and
/// the next caller starts one new attempt, however many call at once.
/// </summary>
public class StoreSetupTests
{
    /// <summary>How many callers come at once.</summary>
    private const int Crowd = 50;

    /// <summary>Long enough for any machine; a test that waits this long has hung.</summary>
    private static readonly TimeSpan TooLong = TimeSpan.FromSeconds(30);

    /// <summary>Work that ends only when the test says so, each attempt handed to the test as it starts.</summary>
    private sealed class HeldWork
    {
        private readonly Channel<TaskCompletionSource> _attempts = Channel.CreateUnbounded<TaskCompletionSource>();
        private int _started;

        /// <summary>How many attempts were started.</summary>
        public int Started => _started;

        /// <summary>One attempt, which waits for the test.</summary>
        public Task RunAsync()
        {
            Interlocked.Increment(ref _started);
            var attempt = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _attempts.Writer.TryWrite(attempt);
            return attempt.Task;
        }

        /// <summary>The next attempt to start, for the test to end.</summary>
        public async Task<TaskCompletionSource> NextAsync()
        {
            TaskCompletionSource? next = null;
            await Assert.ThatAsync(async () => next = await _attempts.Reader.ReadAsync().AsTask().WaitAsync(TooLong),
                Throws.Nothing, "a new attempt starts");
            return next!;
        }
    }

    /// <summary>Callers on many threads at once wait for one attempt, and nobody after them starts another.</summary>
    [Test]
    public async Task ACrowdAtOnce_SharesOneAttempt_AndItIsNeverMadeAgain()
    {
        var work = new HeldWork();
        var setup = new StoreSetup(work.RunAsync);

        // Each thread hands back its wait, so all of them have asked before the attempt is let go.
        var asked = Enumerable.Range(0, Crowd).Select(_ => Task.Factory.StartNew(() => setup.EnsureDoneAsync()));
        Task[] waits = await Task.WhenAll(asked);
        var attempt = await work.NextAsync();
        Assert.That(work.Started, Is.EqualTo(1), "one attempt for them all");

        attempt.SetResult();
        await Assert.ThatAsync(() => Task.WhenAll(waits).WaitAsync(TooLong), Throws.Nothing);
        await Assert.ThatAsync(() => setup.EnsureDoneAsync().WaitAsync(TooLong), Throws.Nothing);
        Assert.That(work.Started, Is.EqualTo(1), "none after it");
    }

    /// <summary>
    /// While the database is down a crowd still makes one attempt: its failure reaches each of them, and the crowd
    /// that comes after it makes one more, which may work.
    /// </summary>
    [Test]
    public async Task AFailedAttempt_ReachesEveryoneWaiting_AndTheNextCrowdMakesOneMore()
    {
        var work = new HeldWork();
        var setup = new StoreSetup(work.RunAsync);
        var down = new IOException("No server answered.");

        var first = Enumerable.Range(0, Crowd).Select(_ => setup.EnsureDoneAsync()).ToArray();
        var attempt = await work.NextAsync();
        Assert.That(work.Started, Is.EqualTo(1), "one attempt for the first crowd");
        attempt.SetException(down);
        foreach (var caller in first)
            await Assert.ThatAsync(() => caller.WaitAsync(TooLong), Throws.Exception.SameAs(down));

        var next = Enumerable.Range(0, Crowd).Select(_ => setup.EnsureDoneAsync()).ToArray();
        (await work.NextAsync()).SetResult();
        await Assert.ThatAsync(() => Task.WhenAll(next).WaitAsync(TooLong), Throws.Nothing);
        Assert.That(work.Started, Is.EqualTo(2), "one more for the next");
    }

    /// <summary>A caller who gives up stops waiting at once, and the attempt goes on for the others.</summary>
    [Test]
    public async Task ACallerWhoGivesUp_LeavesTheAttemptToTheOthers()
    {
        var work = new HeldWork();
        var setup = new StoreSetup(work.RunAsync);
        using var givesUp = new CancellationTokenSource();
        var leaver = setup.EnsureDoneAsync(givesUp.Token);
        var stayer = setup.EnsureDoneAsync();
        var attempt = await work.NextAsync();

        await givesUp.CancelAsync();
        await Assert.ThatAsync(() => leaver.WaitAsync(TooLong), Throws.InstanceOf<OperationCanceledException>());
        attempt.SetResult();

        await Assert.ThatAsync(() => stayer.WaitAsync(TooLong), Throws.Nothing);
        Assert.That(work.Started, Is.EqualTo(1));
    }

    /// <summary>An attempt called off from inside is over too, so the next caller tries again.</summary>
    [Test]
    public async Task AnAttemptCalledOff_IsTriedAgain()
    {
        var work = new HeldWork();
        var setup = new StoreSetup(work.RunAsync);
        var first = setup.EnsureDoneAsync();
        (await work.NextAsync()).SetCanceled();
        await Assert.ThatAsync(() => first.WaitAsync(TooLong), Throws.InstanceOf<OperationCanceledException>());

        var next = setup.EnsureDoneAsync();
        (await work.NextAsync()).SetResult();

        await Assert.ThatAsync(() => next.WaitAsync(TooLong), Throws.Nothing);
    }
}
