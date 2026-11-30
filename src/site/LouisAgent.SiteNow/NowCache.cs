using System.Text.Json;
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
/// Hands out the /now report, asking GitHub at most once in fifteen minutes. When GitHub fails, the last good report
/// stays, with the time it was read, and when its rate limit is spent, GitHub isn't asked again before it resets.
/// With no good report ever read, there is none, so the route can say GitHub couldn't be reached.
/// </summary>
/// <remarks>
/// Cache-Aside in front of a slow source with a small rate limit: a visitor is answered from memory, and only an ask
/// after the wait reads GitHub. Its memory cache is its own, not the host's shared one, so nothing the host sets on
/// its cache, such as a size limit, can push the report out, and that memory runs on the time this cache is given,
/// so an entry runs out by the same clock the cache reads. It holds two entries: the last good report, which never
/// runs out, and the wait, which runs out when GitHub may be asked again, fifteen minutes after a round or at the
/// limit's reset if that is later. A failed round waits too, so an outage costs one round in fifteen minutes and not
/// one a visitor. One round runs at a time, so visitors who come together while the wait has run out cost one round,
/// not many. It is a class, since it owns that lock and that memory, and it lets both go when it is disposed; one
/// lives in a host for as long as the host does.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/azure/architecture/patterns/cache-aside">Microsoft: the Cache-Aside pattern</seealso>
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
    private readonly MemoryCache _cache = new(new MemoryCacheOptions { Clock = new CacheClock(time) });

    /// <summary>Lets the memory and the lock go, once the host is done with the cache.</summary>
    public void Dispose()
    {
        _cache.Dispose();
        _round.Dispose();
    }

    /// <summary>
    /// The report: the one kept while the wait lasts, otherwise a fresh one read from GitHub, or the last good one
    /// when GitHub fails. None when no round has ever read one.
    /// </summary>
    public async Task<NowReport?> ReportAsync(CancellationToken cancellationToken)
    {
        if (IsWaiting) return LastGoodReport;

        await _round.WaitAsync(cancellationToken);
        try
        {
            // Another visitor's round may have read GitHub while this one waited its turn.
            if (!IsWaiting) await ReadAsync(cancellationToken);
            return LastGoodReport;
        }
        finally
        {
            _round.Release();
        }
    }

    /// <summary>GitHub was asked lately, or refused us, and isn't to be asked yet.</summary>
    private bool IsWaiting => _cache.TryGetValue(Entry.Wait, out _);

    /// <summary>The last report a round read, kept whatever happened after.</summary>
    private NowReport? LastGoodReport => _cache.Get<NowReport>(Entry.LastGoodReport);

    /// <summary>
    /// One round: GitHub read and the report kept, or the failure logged with the last report left as it was; then
    /// the wait before the next round.
    /// </summary>
    /// <remarks>
    /// A cancelled ask isn't a failure of GitHub's, so it sets no wait and the next ask tries again.
    /// </remarks>
    private async Task ReadAsync(CancellationToken cancellationToken)
    {
        var readAt = time.GetUtcNow();
        var askAgainAt = readAt + KeptFor;
        try
        {
            var copy = await repo.ReadAsync(RecentDays.For(DateOnly.FromDateTime(readAt.UtcDateTime)),
                cancellationToken);
            var kept = new MemoryCacheEntryOptions { Priority = CacheItemPriority.NeverRemove };
            _cache.Set(Entry.LastGoodReport, copy.ToReport(readAt), kept);
        }
        catch (Exception failure) when (IsGitHubFailure(failure, cancellationToken))
        {
            askAgainAt = AskAgainAt(failure, askAgainAt);
            var unread = GitHubUnreadHoles.Of(askAgainAt, failure);
            log.Log(LogLevel.Warning, NowLogMessage.GitHubUnread, unread);
        }

        _cache.Set(Entry.Wait, askAgainAt, askAgainAt);
    }

    /// <summary>
    /// A failure on GitHub's side or on the way to it: a refusal, a server error, a network that is down, an answer
    /// that isn't the JSON we read, or a call that timed out rather than one the visitor cancelled.
    /// </summary>
    private static bool IsGitHubFailure(Exception failure, CancellationToken cancellationToken) =>
        failure is HttpRequestException or JsonException ||
        failure is TaskCanceledException && !cancellationToken.IsCancellationRequested;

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
