using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.SiteNow.Tests;

/// <summary>
/// The cache asks GitHub at most once in fifteen minutes, keeps the last good report with its time when GitHub fails,
/// waits for the rate limit's reset when the calls are spent, and says there is none when it never read one. GitHub
/// is played by a fake, and the time is a fake clock the test moves.
/// </summary>
public class NowCacheTests
{
    /// <summary>The moment each test starts, the morning the copies were taken.</summary>
    private static readonly DateTimeOffset Start = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    /// <summary>How long a report is kept before GitHub is asked again.</summary>
    private static readonly TimeSpan Kept = TimeSpan.FromMinutes(15);

    /// <summary>The fake GitHub, the fake time, and the cache over them.</summary>
    private sealed record Setup(FakeGitHub GitHub, FakeTimeProvider Time, NowCache Cache);

    /// <summary>
    /// The first ask reads GitHub; another within fifteen minutes is answered from what is kept, with no call; one at
    /// fifteen minutes reads GitHub again, with its new time.
    /// </summary>
    [Test]
    public async Task GitHubIsAskedOnce_InFifteenMinutes()
    {
        var (gitHub, time, cache) = Built();

        var first = await cache.ReportAsync(CancellationToken.None);
        time.Advance(Kept - TimeSpan.FromSeconds(1));
        var kept = await cache.ReportAsync(CancellationToken.None);
        int roundsWithin = gitHub.Rounds;
        time.Advance(TimeSpan.FromSeconds(1));
        var fresh = await cache.ReportAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(first?.ReadAt, Is.EqualTo(Start));
            Assert.That(kept, Is.SameAs(first));
            Assert.That(roundsWithin, Is.EqualTo(1));
            Assert.That(gitHub.Rounds, Is.EqualTo(2));
            Assert.That(fresh?.ReadAt, Is.EqualTo(Start + Kept));
        });
    }

    /// <summary>The report is built by the readers, from the files and the commits GitHub gave.</summary>
    [Test]
    public async Task TheReport_IsMadeByTheReaders()
    {
        var (_, _, cache) = Built();

        var report = await cache.ReportAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(report?.Busy.Select(item => item.Id), Does.Contain("F169"));
            Assert.That(report?.Shipped, Is.Not.Empty);
            Assert.That(report?.Milestones.FirstOrDefault()?.Name, Is.EqualTo("The engine and the API"));
        });
    }

    /// <summary>When GitHub answers a server error, the last good report stays, with the time it was read.</summary>
    [Test]
    public async Task OnAServerError_TheLastGoodReportStays_WithItsTime()
    {
        var (gitHub, time, cache) = Built();
        var good = await cache.ReportAsync(CancellationToken.None);

        time.Advance(Kept);
        gitHub.Failure = FakeGitHub.ServerError;
        var afterFailure = await cache.ReportAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(gitHub.Rounds, Is.EqualTo(2));
            Assert.That(afterFailure, Is.SameAs(good));
            Assert.That(afterFailure?.ReadAt, Is.EqualTo(Start));
        });
    }

    /// <summary>
    /// After a refusal with no calls left, GitHub isn't asked before the limit resets, even when fifteen minutes have
    /// passed, and is asked once it has.
    /// </summary>
    [Test]
    public async Task AfterTheLimitIsSpent_NoCallBeforeItsReset_AndOneAfter()
    {
        var (gitHub, time, cache) = Built();
        await cache.ReportAsync(CancellationToken.None);
        time.Advance(Kept);
        var resetAt = time.GetUtcNow() + TimeSpan.FromMinutes(40);
        gitHub.Failure = () => FakeGitHub.LimitSpent(resetAt);
        await cache.ReportAsync(CancellationToken.None);
        int callsWhenRefused = gitHub.Handler.Requests.Count;

        gitHub.Failure = null;
        time.Advance(TimeSpan.FromMinutes(39));
        var beforeReset = await cache.ReportAsync(CancellationToken.None);
        int callsBeforeReset = gitHub.Handler.Requests.Count;
        time.SetUtcNow(resetAt);
        var afterReset = await cache.ReportAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(beforeReset?.ReadAt, Is.EqualTo(Start));
            Assert.That(callsBeforeReset, Is.EqualTo(callsWhenRefused));
            Assert.That(afterReset?.ReadAt, Is.EqualTo(resetAt));
        });
    }

    /// <summary>With no good report ever read, a server error or a network that is down leaves none.</summary>
    [Test]
    public async Task WithNoReportEverRead_ThereIsNone()
    {
        var (serverDown, _, afterServerError) = Built();
        serverDown.Failure = FakeGitHub.ServerError;
        var (networkDown, _, afterNetworkError) = Built();
        networkDown.Failure = () => throw new HttpRequestException("The network is down.");

        var none = await afterServerError.ReportAsync(CancellationToken.None);
        var stillNone = await afterNetworkError.ReportAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(serverDown.Rounds, Is.EqualTo(1));
            Assert.That(none, Is.Null);
            Assert.That(stillNone, Is.Null);
        });
    }

    /// <summary>
    /// The cache owns its memory, so once it is disposed it can't be asked again: its memory went with it.
    /// </summary>
    [Test]
    public async Task OnceDisposed_ItsMemoryIsGone()
    {
        var (_, _, cache) = Built();
        await cache.ReportAsync(CancellationToken.None);

        cache.Dispose();

        Assert.ThrowsAsync<ObjectDisposedException>(() => cache.ReportAsync(CancellationToken.None));
    }

    /// <summary>
    /// A cache over a fake GitHub and the fake time alone: the cache's own memory reads its time from the same clock.
    /// </summary>
    private static Setup Built()
    {
        var gitHub = new FakeGitHub();
        var time = new FakeTimeProvider(Start);

        var cache = new NowCache(new GitHubRepo(gitHub.Client(), NowOptions.Unset), time,
            NullLogger<NowCache>.Instance);
        return new Setup(gitHub, time, cache);
    }
}
