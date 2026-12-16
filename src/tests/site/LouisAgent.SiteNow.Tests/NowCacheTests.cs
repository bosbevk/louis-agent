using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using LouisAgent.Abstractions.Messages;
using LouisAgent.SiteNow.Messages;
using LouisAgent.SiteNow.Reading.Planning;
using LouisAgent.SiteNow.Tests.Reading.Planning;

namespace LouisAgent.SiteNow.Tests;

/// <summary>
/// The cache asks at most once in fifteen minutes, answers with the report it holds and refreshes it behind. It makes
/// a report from the feed alone when GitHub fails, and keeps the last good one when the feed does.
/// </summary>
public class NowCacheTests
{
    /// <summary>The moment each test starts, the morning the copies were taken.</summary>
    private static readonly DateTimeOffset Start = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    /// <summary>How long a report is kept before GitHub is asked again.</summary>
    private static readonly TimeSpan Kept = TimeSpan.FromMinutes(15);

    /// <summary>
    /// A page of commits where GitHub sent one with no message, which the reader can't make a subject of.
    /// </summary>
    private const string NoMessagePage =
        """[{ "commit": { "message": null, "committer": { "date": "2026-11-30T08:00:00Z" } } }]""";

    /// <summary>The fake GitHub, the fake time, and the cache over them.</summary>
    internal sealed record Setup(FakeGitHub GitHub, FakeTimeProvider Time, NowCache Cache)
    {
        /// <summary>The fake feed the cache reads its work from.</summary>
        public required FakePlanning Planning { get; init; }
    }

    /// <summary>
    /// The first ask reads GitHub; another within fifteen minutes is answered from what is kept, with no call; one at
    /// fifteen minutes gets the kept report and reads GitHub behind it, and the next gets the new report, with its
    /// new time.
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
        var atTheWait = await cache.ReportAsync(CancellationToken.None);
        await cache.Refreshing;
        var fresh = await cache.ReportAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(first?.ReadAt, Is.EqualTo(Start));
            Assert.That(kept, Is.SameAs(first));
            Assert.That(roundsWithin, Is.EqualTo(1));
            Assert.That(atTheWait, Is.SameAs(first));
            Assert.That(gitHub.Rounds, Is.EqualTo(2));
            Assert.That(fresh?.ReadAt, Is.EqualTo(Start + Kept));
        });
    }

    /// <summary>A first report can show Planning work when GitHub is unavailable.</summary>
    [Test]
    public async Task AFirstRoundWithGitHubDown_KeepsThePlanningReport()
    {
        var (gitHub, _, cache) = Built();
        gitHub.Failure = FakeGitHub.ServerError;

        var report = await cache.ReportAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(report, Is.Not.Null);
            Assert.That(report!.Busy.Select(item => item.Id), Does.Contain("F41"));
            Assert.That(report.Shipped.SelectMany(day => day.Items).Select(item => item.Id), Does.Contain("F41.1"));
            Assert.That(report.GitHubActivityAvailable, Is.False);
            Assert.That(gitHub.Rounds, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// A visitor who comes after the wait, with a report kept, gets it at once, while GitHub is still answering the
    /// refresh behind it.
    /// </summary>
    [Test]
    public async Task PastTheWait_AVisitorGetsTheKeptReport_AtOnce()
    {
        var (gitHub, time, cache) = Built();
        var first = await cache.ReportAsync(CancellationToken.None);
        time.Advance(Kept);
        gitHub.Hold = FakeGitHub.NewHold();

        var asked = cache.ReportAsync(CancellationToken.None);
        bool answeredAtOnce = asked.IsCompletedSuccessfully;
        gitHub.Hold.SetResult();
        var answer = await asked;
        await cache.Refreshing;

        Assert.Multiple(() =>
        {
            Assert.That(answeredAtOnce, Is.True);
            Assert.That(answer, Is.SameAs(first));
        });
    }

    /// <summary>
    /// Visitors who come after the wait while one refresh is out start no other: one refresh runs, each of them gets
    /// the kept report, and the visitor after it ends gets the new one.
    /// </summary>
    [Test]
    public async Task PastTheWait_ManyVisitors_StartOneRefresh()
    {
        var (gitHub, time, cache) = Built();
        var first = await cache.ReportAsync(CancellationToken.None);
        time.Advance(Kept);
        gitHub.Hold = FakeGitHub.NewHold();

        var asked = new[]
        {
            cache.ReportAsync(CancellationToken.None), cache.ReportAsync(CancellationToken.None),
            cache.ReportAsync(CancellationToken.None)
        };
        bool answeredAtOnce = asked.All(ask => ask.IsCompletedSuccessfully);
        await gitHub.Held.Task;
        gitHub.Hold.SetResult();
        var answers = await Task.WhenAll(asked);
        await cache.Refreshing;
        var afterTheRefresh = await cache.ReportAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(answeredAtOnce, Is.True);
            Assert.That(answers, Is.All.SameAs(first));
            Assert.That(gitHub.Rounds, Is.EqualTo(2));
            Assert.That(afterTheRefresh?.ReadAt, Is.EqualTo(Start + Kept));
        });
    }

    /// <summary>
    /// A refresh with GitHub down keeps fresh Planning work, marks the missing activity, and waits before another call.
    /// </summary>
    [Test]
    public async Task AGitHubRefreshFailure_UsesPlanningReport_AndWaits()
    {
        var (gitHub, time, cache) = Built();
        var good = await cache.ReportAsync(CancellationToken.None);
        time.Advance(Kept);
        gitHub.Failure = FakeGitHub.ServerError;

        await cache.ReportAsync(CancellationToken.None);
        await cache.Refreshing;
        var partial = await cache.ReportAsync(CancellationToken.None);
        time.Advance(Kept - TimeSpan.FromSeconds(1));
        var within = await cache.ReportAsync(CancellationToken.None);
        await cache.Refreshing;

        Assert.Multiple(() =>
        {
            Assert.That(partial, Is.Not.SameAs(good));
            Assert.That(partial?.ReadAt, Is.EqualTo(Start + Kept));
            Assert.That(partial?.GitHubActivityAvailable, Is.False);
            Assert.That(within, Is.SameAs(partial));
            Assert.That(gitHub.Rounds, Is.EqualTo(2));
        });
    }

    /// <summary>
    /// The wait counts from when a round ends, so a round that took longer than fifteen minutes doesn't leave a wait
    /// that has already run out; the report carries the moment its round ended. It holds for a refresh too.
    /// </summary>
    [Test]
    public async Task TheWait_CountsFromWhenARoundEnds()
    {
        var (gitHub, time, cache) = Built();
        var aSlowCall = TimeSpan.FromMinutes(6);
        gitHub.WhileAnswering = () => time.Advance(aSlowCall);

        var first = await cache.ReportAsync(CancellationToken.None);
        var rightAfter = await cache.ReportAsync(CancellationToken.None);
        time.Advance(Kept);
        await cache.ReportAsync(CancellationToken.None);
        await cache.Refreshing;
        var afterTheRefresh = await cache.ReportAsync(CancellationToken.None);
        await cache.Refreshing;

        // A round reads the Planning page and one page of commits, so the slow GitHub request takes six minutes.
        var aRound = aSlowCall;
        Assert.Multiple(() =>
        {
            Assert.That(first?.ReadAt, Is.EqualTo(Start + aRound));
            Assert.That(rightAfter, Is.SameAs(first));
            Assert.That(afterTheRefresh?.ReadAt, Is.EqualTo(Start + aRound + Kept + aRound));
            Assert.That(gitHub.Rounds, Is.EqualTo(2));
        });
    }

    /// <summary>
    /// The report is built by the readers, from the files and the commits GitHub gave: its busy work is the
    /// roadmap's first milestone's, <c>F41</c> first.
    /// </summary>
    [Test]
    public async Task TheReport_IsMadeByTheReaders()
    {
        var (_, _, cache) = Built();

        var report = await cache.ReportAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(report?.Busy.Select(item => item.Id).FirstOrDefault(), Is.EqualTo("F41"));
            Assert.That(report?.GitHubActivityAvailable, Is.True);
            Assert.That(report?.Shipped, Is.Not.Empty);
            Assert.That(report?.CurrentMilestone?.Name, Is.EqualTo("The engine and the API"));
            Assert.That(report?.Milestones.FirstOrDefault()?.Name, Is.EqualTo("The web and the phone"));
        });
    }

    /// <summary>When GitHub answers a server error, the new Planning report is kept without GitHub activity.</summary>
    [Test]
    public async Task OnAServerError_ThePlanningReportStays_WithItsTime()
    {
        var (gitHub, time, cache) = Built();
        var good = await cache.ReportAsync(CancellationToken.None);

        time.Advance(Kept);
        gitHub.Failure = FakeGitHub.ServerError;
        await cache.ReportAsync(CancellationToken.None);
        await cache.Refreshing;
        var afterFailure = await cache.ReportAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(gitHub.Rounds, Is.EqualTo(2));
            Assert.That(afterFailure, Is.Not.SameAs(good));
            Assert.That(afterFailure?.ReadAt, Is.EqualTo(Start + Kept));
            Assert.That(afterFailure?.GitHubActivityAvailable, Is.False);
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
        await cache.Refreshing;
        int callsWhenRefused = gitHub.Handler.Requests.Count;

        gitHub.Failure = null;
        time.Advance(TimeSpan.FromMinutes(39));
        var beforeReset = await cache.ReportAsync(CancellationToken.None);
        await cache.Refreshing;
        int callsBeforeReset = gitHub.Handler.Requests.Count;
        time.SetUtcNow(resetAt);
        await cache.ReportAsync(CancellationToken.None);
        await cache.Refreshing;
        var afterReset = await cache.ReportAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(beforeReset?.ReadAt, Is.EqualTo(Start + Kept));
            Assert.That(beforeReset?.GitHubActivityAvailable, Is.False);
            Assert.That(callsBeforeReset, Is.EqualTo(callsWhenRefused));
            Assert.That(afterReset?.ReadAt, Is.EqualTo(resetAt));
            Assert.That(afterReset?.GitHubActivityAvailable, Is.True);
        });
    }

    /// <summary>With both sources down and no report read before, there is no report.</summary>
    [Test]
    public async Task WithNoReportEverRead_ThereIsNone()
    {
        var server = Built();
        server.GitHub.Failure = FakeGitHub.ServerError;
        server.Planning.Failure = FakePlanning.ServerError;
        var network = Built();
        network.GitHub.Failure = () => throw new HttpRequestException("The network is down.");
        network.Planning.Failure = FakePlanning.ServerError;

        var none = await server.Cache.ReportAsync(CancellationToken.None);
        var stillNone = await network.Cache.ReportAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(server.GitHub.Rounds, Is.EqualTo(1));
            Assert.That(none, Is.Null);
            Assert.That(stillNone, Is.Null);
        });
    }

    /// <summary>
    /// Visitors who come together while GitHub is still answering cost one round: the second waits for the first's
    /// round and gets its report.
    /// </summary>
    [Test]
    public async Task VisitorsWhoComeTogether_CostOneRound()
    {
        var (gitHub, _, cache) = Built();
        gitHub.Hold = FakeGitHub.NewHold();

        var first = cache.ReportAsync(CancellationToken.None);
        await gitHub.Held.Task;
        var second = cache.ReportAsync(CancellationToken.None);
        gitHub.Hold.SetResult();
        var reports = await Task.WhenAll(first, second);

        Assert.Multiple(() =>
        {
            Assert.That(gitHub.Rounds, Is.EqualTo(1));
            Assert.That(reports[0], Is.Not.Null);
            Assert.That(reports[1], Is.SameAs(reports[0]));
        });
    }

    /// <summary>
    /// After a server error, GitHub isn't asked again within fifteen minutes, and is once they have passed.
    /// </summary>
    [Test]
    public async Task AfterAServerError_NoCallWithinFifteenMinutes()
    {
        var (gitHub, time, cache) = Built();
        gitHub.Failure = FakeGitHub.ServerError;
        await cache.ReportAsync(CancellationToken.None);

        time.Advance(Kept - TimeSpan.FromSeconds(1));
        await cache.ReportAsync(CancellationToken.None);
        int roundsWithin = gitHub.Rounds;
        time.Advance(TimeSpan.FromSeconds(1));
        await cache.ReportAsync(CancellationToken.None);
        await cache.Refreshing;

        Assert.Multiple(() =>
        {
            Assert.That(roundsWithin, Is.EqualTo(1));
            Assert.That(gitHub.Rounds, Is.EqualTo(2));
        });
    }

    /// <summary>
    /// A commits call that times out, with no visitor having cancelled, is GitHub failing alone: the report is made
    /// from the feed, and the cache waits like after any other failure.
    /// </summary>
    [Test]
    public async Task ATimeout_IsGitHubFailingAlone_WithItsWait()
    {
        var (gitHub, time, cache) = Built();
        gitHub.Failure = () => throw new TaskCanceledException("The call to GitHub timed out.");

        var report = await cache.ReportAsync(CancellationToken.None);
        time.Advance(Kept - TimeSpan.FromSeconds(1));
        await cache.ReportAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(report, Is.Not.Null);
            Assert.That(report!.Busy.Select(item => item.Id), Does.Contain("F41"));
            Assert.That(report.GitHubActivityAvailable, Is.False);
            Assert.That(gitHub.Rounds, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// When the feed fails and a report is kept, that report stays as it was, and the cache waits before asking again.
    /// </summary>
    [Test]
    public async Task TheFeedFailing_LeavesTheKeptReport_AndWaits()
    {
        var server = Built();
        var (gitHub, time, cache) = server;
        var good = await cache.ReportAsync(CancellationToken.None);
        time.Advance(Kept);
        server.Planning.Failure = FakePlanning.ServerError;

        await cache.ReportAsync(CancellationToken.None);
        await cache.Refreshing;
        var afterFailure = await cache.ReportAsync(CancellationToken.None);
        time.Advance(Kept - TimeSpan.FromSeconds(1));
        var within = await cache.ReportAsync(CancellationToken.None);
        await cache.Refreshing;

        Assert.Multiple(() =>
        {
            Assert.That(afterFailure, Is.SameAs(good));
            Assert.That(within, Is.SameAs(good));
            Assert.That(gitHub.Rounds, Is.EqualTo(2));
        });
    }

    /// <summary>
    /// When the feed times out while GitHub's limit is spent, the feed's failure sets the wait and is the one logged.
    /// </summary>
    [Test]
    public async Task TheFeedTimingOut_WithTheLimitSpent_DecidesTheWait()
    {
        const string timedOut = "The call to the feed timed out.";
        var log = new RecordedLog<NowCache>();
        var server = Built(log);
        server.Planning.Failure = () => throw new TaskCanceledException(timedOut);

        await AssertTheFeedDecidesTheWaitAsync(server, log, timedOut);
    }

    /// <summary>
    /// When the feed is refused after GitHub's limit was already found spent, the feed's failure still sets the wait
    /// and is the one logged.
    /// </summary>
    [Test]
    public async Task TheFeedRefused_AfterTheSpentLimit_DecidesTheWait()
    {
        const string serverError = "500 (Internal Server Error)";
        var log = new RecordedLog<NowCache>();
        var server = Built(log);
        server.Planning.Failure = FakePlanning.ServerError;
        server.Planning.HoldUntilTheAskersThreadIsFree();

        await AssertTheFeedDecidesTheWaitAsync(server, log, serverError);
    }

    /// <summary>
    /// With the feed set to fail and GitHub's limit spent for forty minutes, the round logs the feed's reason alone,
    /// and a visit after fifteen minutes starts another.
    /// </summary>
    private static async Task AssertTheFeedDecidesTheWaitAsync(Setup server, RecordedLog<NowCache> log, string reason)
    {
        var resetAt = Start + TimeSpan.FromMinutes(40);
        server.GitHub.Failure = () => FakeGitHub.LimitSpent(resetAt);

        await server.Cache.ReportAsync(CancellationToken.None);
        string said = log.Lines.Single().Line;
        server.Time.Advance(Kept);
        await server.Cache.ReportAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(server.Planning.Rounds, Is.EqualTo(2));
            Assert.That(said, Does.Contain(reason));
            Assert.That(said, Does.Not.Contain(MessageText.Format(NowErrorMessage.RateLimitSpent)));
        });
    }

    /// <summary>
    /// A visitor who leaves while GitHub is being read doesn't stop the round: it finishes and keeps its report, and
    /// the next visitor gets it with no second round.
    /// </summary>
    [Test]
    public async Task AVisitorWhoLeaves_DoesNotStopTheRound()
    {
        var (gitHub, _, cache) = Built();
        gitHub.Hold = FakeGitHub.NewHold();
        using var leaves = new CancellationTokenSource();

        var leaving = cache.ReportAsync(leaves.Token);
        await gitHub.Held.Task;
        await leaves.CancelAsync();
        gitHub.Hold.SetResult();
        var left = await leaving;
        var next = await cache.ReportAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(left, Is.Not.Null);
            Assert.That(next, Is.SameAs(left));
            Assert.That(gitHub.Rounds, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// A GitHub response that cannot become commit data falls back to fresh Planning work and still observes the wait.
    /// </summary>
    [Test]
    public async Task AnUnexpectedGitHubResponse_UsesPlanningReport_AndWaits()
    {
        var (gitHub, time, cache) = Built();
        var good = await cache.ReportAsync(CancellationToken.None);
        time.Advance(Kept);
        gitHub.CommitPages[0] = NoMessagePage;

        await cache.ReportAsync(CancellationToken.None);
        await cache.Refreshing;
        var afterFailure = await cache.ReportAsync(CancellationToken.None);
        time.Advance(Kept - TimeSpan.FromSeconds(1));
        var within = await cache.ReportAsync(CancellationToken.None);
        await cache.Refreshing;

        Assert.Multiple(() =>
        {
            Assert.That(afterFailure, Is.Not.SameAs(good));
            Assert.That(afterFailure?.ReadAt, Is.EqualTo(Start + Kept));
            Assert.That(afterFailure?.GitHubActivityAvailable, Is.False);
            Assert.That(within, Is.SameAs(afterFailure));
            Assert.That(gitHub.Rounds, Is.EqualTo(2));
        });
    }

    /// <summary>
    /// A cache over a fake GitHub and the fake time alone: the cache's own memory reads its time from the same clock.
    /// It logs nowhere, unless a test hands in a log to read what it said.
    /// </summary>
    internal static Setup Built(ILogger<NowCache>? log = null)
    {
        var gitHub = new FakeGitHub();
        var planning = new FakePlanning();
        var time = new FakeTimeProvider(Start);

        var reader = new GitHubRepo(gitHub.Client(), NullLogger<GitHubRepo>.Instance);

        var planningReader = new PlanningRepo(planning.Client());
        var cache = new NowCache(reader, planningReader, time, log ?? NullLogger<NowCache>.Instance);
        return new Setup(gitHub, time, cache) { Planning = planning };
    }
}
