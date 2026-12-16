using LouisAgent.Abstractions.Logging;
using LouisAgent.SiteNow.GitHub;
using LouisAgent.SiteNow.Messages;
using LouisAgent.SiteNow.Messages.Holes;
using LouisAgent.SiteNow.Reading;
using LouisAgent.SiteNow.Reading.Commits;
using LouisAgent.SiteNow.Reading.Planning;
using LouisAgent.Web.Now;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace LouisAgent.SiteNow;

/// <summary>
/// Hands out the /now report, asking the work feed and GitHub's commits at most once in fifteen minutes. A visitor gets
/// the last good report at once, and an old one is refreshed behind them; with none ever read there is none.
/// </summary>
/// <remarks>
/// Cache-Aside with stale-while-revalidate, in front of slow sources: nobody waits on the feed or the commits while
/// there is a report to show, and an outage costs one round in fifteen minutes, not one a visitor. How a round is
/// shared, waited for and stopped is told in the project's design doc, *The cache in front of the sources*.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/azure/architecture/patterns/cache-aside">Microsoft: the Cache-Aside pattern</seealso>
/// <seealso href="https://www.rfc-editor.org/rfc/rfc5861#section-3">RFC 5861: stale-while-revalidate</seealso>
/// <seealso href="https://learn.microsoft.com/dotnet/standard/garbage-collection/implementing-disposeasync">Microsoft: implement a DisposeAsync method</seealso>
/// <seealso href="https://learn.microsoft.com/dotnet/standard/design-guidelines/dispose-pattern">Microsoft: the dispose pattern's design guidelines</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0046-dates-are-utc.md">ADR 0046: dates are UTC</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
public sealed class NowCache(GitHubRepo gitHub, PlanningRepo planning, TimeProvider time, ILogger<NowCache> log)
    : IAsyncDisposable, IDisposable
{
    /// <summary>How long a round's report is kept before both sources are asked again.</summary>
    public static readonly TimeSpan KeptFor = TimeSpan.FromMinutes(15);

    /// <summary>The two entries the cache holds in the memory cache.</summary>
    private enum Entry
    {
        LastGoodReport,
        Wait,
    }

    /// <summary>Held while a visitor decides on a round and while the cache is let go.</summary>
    private readonly object _gate = new();

    /// <summary>The cache's own memory, not the host's, so nothing the host sets can push the report out.</summary>
    private readonly MemoryCache _cache = MemoryOn(time);

    /// <summary>What a round runs on, so a visitor who leaves can't cut it off.</summary>
    private readonly CancellationTokenSource _stopping = new();

    /// <summary>The round out, or the last one, which answers with the last good report.</summary>
    private Task<NowReport?> _round = Task.FromResult<NowReport?>(null);

    /// <summary>The cache is being let go, or was.</summary>
    private bool _disposed;

    /// <summary>The round still out, if any, so a test can wait for it to end.</summary>
    internal Task Refreshing => _round;

    /// <summary>Stops the round out, waits for it to end, then lets the memory and the token go.</summary>
    public async ValueTask DisposeAsync()
    {
        if (!TryStop(out var round)) return;

        await round;
        LetGo();
    }

    /// <summary>The same, for a host that lets its parts go synchronously.</summary>
    public void Dispose()
    {
        if (!TryStop(out var round)) return;

        round.GetAwaiter().GetResult();
        LetGo();
    }

    /// <summary>
    /// The kept report at once, or, when none was ever read, the one the next round reads. None when no round has
    /// read one.
    /// </summary>
    public async Task<NowReport?> ReportAsync(CancellationToken cancellationToken)
    {
        if (TryAnswerAtOnce(out var report, out var round, out bool another)) return report;

        // The visitor's token only stops them waiting on another visitor's round; a round they started answers them.
        return another ? await round.WaitAsync(cancellationToken) : await round;
    }

    /// <summary>
    /// Decides a visit behind the gate: the report to answer with at once, or the round to wait for. A round starts
    /// here when the wait has run out.
    /// </summary>
    private bool TryAnswerAtOnce(out NowReport? report, out Task<NowReport?> round, out bool another)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            report = LastGoodReport;
            another = !_round.IsCompleted;
            round = _round;
            if (IsWaiting) return true;

            round = StartRound();
            return report is not null;
        }
    }

    /// <summary>Starts a round unless one is already out, and gives back the one out.</summary>
    private Task<NowReport?> StartRound()
    {
        if (!_round.IsCompleted) return _round;

        // Off the visitor's thread, so no part of the round is theirs to wait for.
        _round = Task.Run(RoundAsync);
        return _round;
    }

    /// <summary>One round, answered with the last good report as it leaves it.</summary>
    private async Task<NowReport?> RoundAsync()
    {
        await ReadAsync();
        return LastGoodReport;
    }

    /// <summary>Marks the cache as going and stops the round out, giving it back to wait for; once only.</summary>
    private bool TryStop(out Task round)
    {
        lock (_gate)
        {
            round = _round;
            if (_disposed) return false;

            _disposed = true;
        }

        _stopping.Cancel();
        return true;
    }

    /// <summary>Lets the memory and the token go, once no round is left to use them.</summary>
    private void LetGo()
    {
        _cache.Dispose();
        _stopping.Dispose();
    }

    /// <summary>A memory of the cache's own, on the time the cache is given.</summary>
    private static MemoryCache MemoryOn(TimeProvider time)
    {
        var onTheCachesTime = new MemoryCacheOptions { Clock = new CacheClock(time) };
        return new MemoryCache(onTheCachesTime);
    }

    /// <summary>The sources were asked lately, or refused us, and aren't to be asked yet.</summary>
    private bool IsWaiting => _cache.TryGetValue(Entry.Wait, out _);

    /// <summary>The last report a round read, kept whatever happened after.</summary>
    private NowReport? LastGoodReport => _cache.Get<NowReport>(Entry.LastGoodReport);

    /// <summary>
    /// One round: it asks the feed and GitHub, keeps the report they make, and sets the wait before the next. With
    /// GitHub alone failing the feed still makes a report; with the feed failing the last one stays.
    /// </summary>
    private async Task ReadAsync()
    {
        DateTimeOffset askAgainAt;
        try
        {
            var recent = RecentDays.For(DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime));
            var copyTask = planning.ReadAsync(_stopping.Token);
            var commitsTask = gitHub.ReadCommitsAsync(recent.Start, _stopping.Token);
            Exception? commitsFailure = null;
            try
            {
                await Task.WhenAll(copyTask, commitsTask);
            }
            catch (Exception failure) when (!_stopping.IsCancellationRequested)
            {
                // The feed is the report, so its own failure ends the round, whichever source failed first.
                await copyTask;
                // A commits call that timed out is cancelled with no exception of its own: it is GitHub failing alone.
                commitsFailure = commitsTask.Exception?.GetBaseException() ?? failure;
            }

            // The report carries the moment its round ended, and the wait counts from it.
            var readAt = time.GetUtcNow();
            var kept = new MemoryCacheEntryOptions { Priority = CacheItemPriority.NeverRemove };
            var commits = commitsTask.IsCompletedSuccessfully ? commitsTask.Result : Array.Empty<Commit>();
            var report = copyTask.Result.ToReport(commits, readAt) with
            {
                GitHubActivityAvailable = commitsFailure is null
            };
            _cache.Set(Entry.LastGoodReport, report, kept);
            if (commitsFailure is null)
            {
                askAgainAt = readAt + KeptFor;
            }
            else
            {
                askAgainAt = AskAgainAt(commitsFailure, readAt + KeptFor);
                LogUnread(commitsFailure, askAgainAt);
            }
        }
        // Stopped because the cache is going: the sources didn't fail, so nothing is logged and no wait is set.
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
            return;
        }
        // Any other failure waits too, so an outage costs one round in fifteen minutes.
        catch (Exception failure)
        {
            askAgainAt = AskAgainAt(failure, time.GetUtcNow() + KeptFor);
            LogUnread(failure, askAgainAt);
        }

        _cache.Set(Entry.Wait, askAgainAt, askAgainAt);
    }

    /// <summary>Says in the log why a source couldn't be read, and when it is asked again.</summary>
    private void LogUnread(Exception failure, DateTimeOffset askAgainAt)
    {
        var unread = SourceUnreadHoles.Of(askAgainAt, failure);
        log.Log(LogLevel.Warning, NowLogMessage.DataUnread, unread);
    }

    /// <summary>
    /// When to ask again after a failure: after the usual wait, or at the rate limit's reset when that is later.
    /// </summary>
    private static DateTimeOffset AskAgainAt(Exception failure, DateTimeOffset afterTheWait) =>
        failure switch
        {
            GitHubLimitedException { Limit.ResetAt: var resetAt } when resetAt > afterTheWait => resetAt,
            _ => afterTheWait
        };
}
