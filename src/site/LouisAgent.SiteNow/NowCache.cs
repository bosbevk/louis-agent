using LouisAgent.Composition.Logging;
using LouisAgent.SiteNow.GitHub;
using LouisAgent.SiteNow.Messages;
using LouisAgent.SiteNow.Messages.Holes;
using LouisAgent.SiteNow.Reading;
using LouisAgent.Web.Now;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace LouisAgent.SiteNow;

/// <summary>
/// Hands out the /now report, asking GitHub at most once in fifteen minutes. Once it holds a report, a visitor gets it
/// at once, and a report past its fifteen minutes is refreshed behind them. When GitHub fails, the last good report
/// stays, with the time it was read, and when its rate limit is spent, GitHub isn't asked again before it resets.
/// With no good report ever read, there is none, so the route can say GitHub couldn't be reached.
/// </summary>
/// <remarks>
/// Cache-Aside in front of a slow source with a small rate limit: a visitor is answered from memory, and only an ask
/// after the wait reads GitHub. With a report kept, that ask is answered with it and starts one refresh in the
/// background, stale-while-revalidate, so nobody waits on GitHub while a report is there to show; only when none was
/// ever read does a visitor wait for the round. Its memory cache is its own, not the host's shared one, so nothing
/// the host sets on its cache, such as a size limit, can push the report out, and that memory runs on the time this
/// cache is given, so an entry runs out by the same clock the cache reads. It holds two entries: the last good
/// report, which never runs out, and the wait, which runs out when GitHub may be asked again, fifteen minutes after a
/// round ends or at the limit's reset if that is later. A failed round waits too, so an outage costs one round in
/// fifteen minutes and not one a visitor. One round runs at a time, behind one lock, so visitors who come together
/// cost one round, not many. A round runs on the cache's own token, never a visitor's, so a visitor who leaves can't
/// cut it off. It is a class, since it owns that lock, that memory, that token and the refresh, and it stops the one
/// and lets the rest go when it is disposed; one lives in a host for as long as the host does.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/azure/architecture/patterns/cache-aside">Microsoft: the Cache-Aside pattern</seealso>
/// <seealso href="https://www.rfc-editor.org/rfc/rfc5861#section-3">RFC 5861: stale-while-revalidate</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0046-dates-are-utc.md">ADR 0046: dates are UTC</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
public sealed class NowCache(GitHubRepo repo, TimeProvider time, ILogger<NowCache> log) : IDisposable
{
    /// <summary>How long a round's report is kept before GitHub is asked again.</summary>
    public static readonly TimeSpan KeptFor = TimeSpan.FromMinutes(15);

    /// <summary>The two entries the cache holds in the memory cache.</summary>
    private enum Entry
    {
        LastGoodReport,
        Wait,
    }

    /// <summary>Lets one round read GitHub at a time.</summary>
    private readonly SemaphoreSlim _round = new(1, 1);

    /// <summary>The cache's own memory, whose entries run out by the cache's time.</summary>
    private readonly MemoryCache _cache = MemoryOn(time);

    /// <summary>
    /// What a round runs on: the cache's own token, which no visitor holds, so only the cache going away stops one.
    /// </summary>
    private readonly CancellationTokenSource _stopping = new();

    /// <summary>The refresh running behind the kept report, or a finished one when none is out.</summary>
    private Task _refresh = Task.CompletedTask;

    /// <summary>The refresh still out, if any, so a test can wait for it to end.</summary>
    internal Task Refreshing => _refresh;

    /// <summary>Stops a round still out, then lets the memory, the lock and the token go.</summary>
    public void Dispose()
    {
        // The refresh writes to the memory, so it ends before the memory goes.
        _stopping.Cancel();
        _refresh.Wait();
        _cache.Dispose();
        _round.Dispose();
        _stopping.Dispose();
    }

    /// <summary>
    /// The report: the one kept, at once, refreshed behind the visitor once its wait has run out; or, when none was
    /// ever read, a fresh one from GitHub, which the visitor waits for. None when no round has read one.
    /// </summary>
    /// <remarks>
    /// Guard clauses, one case each: a wait still on, a report to answer with, and last the visitor with nothing to
    /// show, who waits their turn. The visitor's token only lets them stop waiting for that turn. Once a round starts
    /// it is the cache's, so a visitor who leaves can't cut it off and leave the next to start it all again.
    /// </remarks>
    public async Task<NowReport?> ReportAsync(CancellationToken cancellationToken)
    {
        if (IsWaiting) return LastGoodReport;
        if (LastGoodReport is { } kept)
        {
            RefreshBehind();
            return kept;
        }

        await _round.WaitAsync(cancellationToken);
        try
        {
            // Another visitor's round may have read GitHub while this one waited its turn.
            if (!IsWaiting) await ReadAsync();
            return LastGoodReport;
        }
        finally
        {
            _round.Release();
        }
    }

    /// <summary>Starts one refresh behind the kept report, unless one is already out, and waits for none.</summary>
    private void RefreshBehind()
    {
        // A refresh already out holds the lock, so this visitor starts no other.
        if (!_round.Wait(0)) return;

        // Off the visitor's thread, so no part of the round is theirs to wait for.
        _refresh = Task.Run(RefreshAsync);
    }

    /// <summary>One round behind the kept report, on the lock taken for it, let go when the round ends.</summary>
    private async Task RefreshAsync()
    {
        try
        {
            // A round that ended while the lock was being taken has set the wait again.
            if (!IsWaiting) await ReadAsync();
        }
        finally
        {
            _round.Release();
        }
    }

    /// <summary>A memory of the cache's own, on the time the cache is given.</summary>
    private static MemoryCache MemoryOn(TimeProvider time)
    {
        var onTheCachesTime = new MemoryCacheOptions { Clock = new CacheClock(time) };
        return new MemoryCache(onTheCachesTime);
    }

    /// <summary>GitHub was asked lately, or refused us, and isn't to be asked yet.</summary>
    private bool IsWaiting => _cache.TryGetValue(Entry.Wait, out _);

    /// <summary>The last report a round read, kept whatever happened after.</summary>
    private NowReport? LastGoodReport => _cache.Get<NowReport>(Entry.LastGoodReport);

    /// <summary>
    /// One round: GitHub read and the report kept, or the failure logged with the last report left as it was; then
    /// the wait before the next round, counted from when this one ended, whatever happened.
    /// </summary>
    /// <remarks>
    /// It runs on the cache's own token, so the client's timeout bounds a call and only the cache going away stops
    /// one. Every failure is caught, a refusal, a server error, a network that is down, a timeout, an answer that
    /// isn't the JSON we read, or one nobody planned for: any of them sets the wait, so a failure costs one round in
    /// fifteen minutes and never one a visitor. The wait counts from the round's end, so a slow round can't leave a
    /// wait that has already run out.
    /// </remarks>
    private async Task ReadAsync()
    {
        DateTimeOffset askAgainAt;
        try
        {
            var recent = RecentDays.For(DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime));
            var copy = await repo.ReadAsync(recent, _stopping.Token);

            // The report carries the moment its round ended, and the wait counts from it.
            var readAt = time.GetUtcNow();
            var kept = new MemoryCacheEntryOptions { Priority = CacheItemPriority.NeverRemove };
            _cache.Set(Entry.LastGoodReport, copy.ToReport(readAt), kept);
            askAgainAt = readAt + KeptFor;
        }
        catch (Exception failure)
        {
            askAgainAt = AskAgainAt(failure, time.GetUtcNow() + KeptFor);
            var unread = GitHubUnreadHoles.Of(askAgainAt, failure);
            log.Log(LogLevel.Warning, NowLogMessage.GitHubUnread, unread);
        }

        _cache.Set(Entry.Wait, askAgainAt, askAgainAt);
    }

    /// <summary>
    /// When to ask again after a failure: after the usual wait, or at the rate limit's reset when the limit is spent
    /// and resets later.
    /// </summary>
    /// <remarks>A switch expression on the failure's shape, one arm per case.</remarks>
    private static DateTimeOffset AskAgainAt(Exception failure, DateTimeOffset afterTheWait) =>
        failure switch
        {
            GitHubLimitedException { Limit.ResetAt: var resetAt } when resetAt > afterTheWait => resetAt,
            _ => afterTheWait
        };
}
