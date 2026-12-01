using LouisAgent.Web.Now;

namespace LouisAgent.SiteNow.Tests;

/// <summary>
/// Letting the cache go stops whatever round is out, a first read a visitor waits on or a refresh behind a kept
/// report, and waits for it to end before its memory goes, so a host that shuts down never turns a visitor's ask
/// into an error. A round it stops isn't GitHub's failure, so nothing is logged for it. Once it is gone it can't be
/// asked again. GitHub is played by a fake whose calls a test holds, so a round is still out when the cache goes.
/// </summary>
public class NowCacheDisposalTests
{
    /// <summary>The longest a test waits for the cache to go, or a visitor's ask to end, before it fails.</summary>
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(10);

    /// <summary>How long GitHub's answer takes to come after the cache is let go: ample for the cache to go.</summary>
    private static readonly TimeSpan AMoment = TimeSpan.FromMilliseconds(200);

    /// <summary>
    /// How often a visitor and the cache going are started together: a race needs many tries to meet its gap.
    /// </summary>
    private const int Tries = 300;

    /// <summary>
    /// The cache going away stops a refresh still out, rather than wait on GitHub for it.
    /// </summary>
    [Test]
    public async Task Disposing_StopsARefreshStillOut()
    {
        var (gitHub, time, cache) = NowCacheTests.Built();
        await cache.ReportAsync(CancellationToken.None);
        time.Advance(NowCache.KeptFor);
        gitHub.Hold = FakeGitHub.NewHold();
        await cache.ReportAsync(CancellationToken.None);
        await gitHub.Held.Task;

        var disposing = Task.Run(cache.Dispose);

        Assert.That(() => disposing.WaitAsync(TimeLimit), Throws.Nothing);
    }

    /// <summary>
    /// A visitor waiting on the first read when the cache goes isn't answered with an error: the cache waits for the
    /// read to end before its memory goes, even when GitHub's answer comes a moment after the read was told to stop.
    /// </summary>
    [Test]
    public async Task Disposing_WaitsForAFirstReadStillOut_AndItsVisitorGetsNoError()
    {
        var (gitHub, _, cache) = NowCacheTests.Built();
        gitHub.Hold = FakeGitHub.NewHold();
        gitHub.HoldOutlastsCancellation = true;
        var asked = cache.ReportAsync(CancellationToken.None);
        await gitHub.Held.Task;

        // The cache is let go, and GitHub answers a moment later, once a cache that didn't wait would have gone.
        var disposing = Task.Run(cache.Dispose);
        await Task.WhenAny(disposing, Task.Delay(AMoment));
        gitHub.Hold.SetResult();

        Assert.Multiple(() =>
        {
            Assert.That(() => disposing.WaitAsync(TimeLimit), Throws.Nothing);
            Assert.That(() => asked.WaitAsync(TimeLimit), Throws.Nothing);
        });
    }

    /// <summary>
    /// A host's container lets the cache go asynchronously, and that way too it stops a first read still out and
    /// answers its visitor with no report.
    /// </summary>
    [Test]
    public async Task DisposingAsynchronously_StopsAFirstReadStillOut()
    {
        var (gitHub, _, cache) = NowCacheTests.Built();
        gitHub.Hold = FakeGitHub.NewHold();
        var asked = cache.ReportAsync(CancellationToken.None);
        await gitHub.Held.Task;
        await cache.DisposeAsync().AsTask().WaitAsync(TimeLimit);
        var answer = await asked.WaitAsync(TimeLimit);

        Assert.That(answer, Is.Null);
    }

    /// <summary>
    /// A visitor who starts a refresh just as the cache goes leaves no round behind: either the visitor is told the
    /// cache is gone, or the refresh starts and the cache stops it and waits for it. Either way, the refresh never
    /// runs on, or fails, after the cache's memory went.
    /// </summary>
    [Test]
    public async Task Disposing_WhileAVisitorStartsARefresh_LeavesNoRoundBehind()
    {
        for (int tried = 0; tried < Tries; tried++)
        {
            var (gitHub, time, cache) = NowCacheTests.Built();
            await cache.ReportAsync(CancellationToken.None);
            time.Advance(NowCache.KeptFor);
            gitHub.Hold = FakeGitHub.NewHold();

            // The visitor and the cache going start on threads of their own, at the same moment.
            using var together = new Barrier(2);
            var visiting = Task.Run(Visit);
            var disposing = Task.Run(Dispose);
            await disposing.WaitAsync(TimeLimit);
            await Task.WhenAny(visiting).WaitAsync(TimeLimit);

            Assert.That(() => cache.Refreshing.WaitAsync(TimeLimit), Throws.Nothing, $"Try {tried}");
            Assert.That(visiting.Exception?.InnerException, Is.Null.Or.InstanceOf<ObjectDisposedException>());
            continue;

            // A visitor who comes past the wait, so a refresh is theirs to start.
            Task<NowReport?> Visit()
            {
                together.SignalAndWait();
                return cache.ReportAsync(CancellationToken.None);
            }

            // The host letting the cache go.
            void Dispose()
            {
                together.SignalAndWait();
                cache.Dispose();
            }
        }
    }

    /// <summary>
    /// A refresh the cache stops as it goes is not GitHub failing, so it logs nothing: no warning that GitHub
    /// couldn't be read is written while the host shuts down.
    /// </summary>
    [Test]
    public async Task Disposing_LogsNoFailure_ForTheRoundItStops()
    {
        var log = new RecordedLog<NowCache>();
        var (gitHub, time, cache) = NowCacheTests.Built(log);
        await cache.ReportAsync(CancellationToken.None);
        time.Advance(NowCache.KeptFor);
        gitHub.Hold = FakeGitHub.NewHold();
        await cache.ReportAsync(CancellationToken.None);
        await gitHub.Held.Task;

        await Task.Run(cache.Dispose).WaitAsync(TimeLimit);

        Assert.That(log.Lines, Is.Empty);
    }

    /// <summary>
    /// Once the cache is gone it can't be asked again: a visitor who comes after is told it is disposed.
    /// </summary>
    [Test]
    public async Task OnceDisposed_ItCantBeAskedAgain()
    {
        var (_, _, cache) = NowCacheTests.Built();
        await cache.ReportAsync(CancellationToken.None);

        cache.Dispose();

        Assert.ThrowsAsync<ObjectDisposedException>(() => cache.ReportAsync(CancellationToken.None));
    }
}
