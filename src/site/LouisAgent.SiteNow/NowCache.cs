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
/// fifteen minutes and not one a visitor. One round runs at a time: a round, a first read or a refresh, is one task
/// the visitors share, so visitors who come together cost one round, not many. A round runs on the cache's own token,
/// never a visitor's, so a visitor who leaves can't cut it off.
/// <para>
/// It is a class, since it owns that memory, that token and the round out, and it lets them go when the host lets it
/// go. A round is started only behind the gate that letting go takes too, so none starts once the cache is going; the
/// one out is stopped and waited for before the memory goes, since it writes there, and a round stopped that way logs
/// nothing, since GitHub didn't fail. It lets go both ways, as Microsoft's guidance on implementing
/// <c>DisposeAsync</c> advises a class to be ready for either: asynchronously, as a host's container does, and
/// synchronously, for a host that only knows <see cref="IDisposable"/>. It is sealed, so its cleanup is in the two
/// methods themselves, with no <c>DisposeAsyncCore</c>. Letting go twice does nothing the second time, and a visitor
/// who comes once it has gone is told so with an <see cref="ObjectDisposedException"/>, as .NET's design guidelines
/// ask of a member that can't be used after disposal. One lives in a host for as long as the host does.
/// </para>
/// </remarks>
/// <seealso href="https://learn.microsoft.com/azure/architecture/patterns/cache-aside">Microsoft: the Cache-Aside pattern</seealso>
/// <seealso href="https://www.rfc-editor.org/rfc/rfc5861#section-3">RFC 5861: stale-while-revalidate</seealso>
/// <seealso href="https://learn.microsoft.com/dotnet/standard/garbage-collection/implementing-disposeasync">Microsoft: implement a DisposeAsync method</seealso>
/// <seealso href="https://learn.microsoft.com/dotnet/standard/design-guidelines/dispose-pattern">Microsoft: the dispose pattern's design guidelines</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0046-dates-are-utc.md">ADR 0046: dates are UTC</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
public sealed class NowCache(GitHubRepo repo, TimeProvider time, ILogger<NowCache> log) : IAsyncDisposable, IDisposable
{
    /// <summary>How long a round's report is kept before GitHub is asked again.</summary>
    public static readonly TimeSpan KeptFor = TimeSpan.FromMinutes(15);

    /// <summary>The two entries the cache holds in the memory cache.</summary>
    private enum Entry
    {
        LastGoodReport,
        Wait,
    }

    /// <summary>
    /// Held while a visitor decides on a round and while the cache is let go, so the two never cross.
    /// </summary>
    private readonly object _gate = new();

    /// <summary>The cache's own memory, whose entries run out by the cache's time.</summary>
    private readonly MemoryCache _cache = MemoryOn(time);

    /// <summary>
    /// What a round runs on: the cache's own token, which no visitor holds, so only the cache going away stops one.
    /// </summary>
    private readonly CancellationTokenSource _stopping = new();

    /// <summary>
    /// The round out, a first read or a refresh, or the last one, ended. It answers with the last good report as the
    /// round left it.
    /// </summary>
    private Task<NowReport?> _round = Task.FromResult<NowReport?>(null);

    /// <summary>The cache is being let go, or was: no round starts, and no visitor is answered.</summary>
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

    /// <summary>
    /// The same, for a host that lets its parts go synchronously: it blocks until the round has ended.
    /// </summary>
    public void Dispose()
    {
        if (!TryStop(out var round)) return;

        round.GetAwaiter().GetResult();
        LetGo();
    }

    /// <summary>
    /// The report: the one kept, at once, refreshed behind the visitor once its wait has run out; or, when none was
    /// ever read, a fresh one from GitHub, which the visitor waits for. None when no round has read one.
    /// </summary>
    /// <remarks>
    /// Guard clauses, one case each, decided behind the gate: a cache that is gone, a wait still on, a report to
    /// answer with while a round refreshes it, and last the visitor with nothing to show, who waits for the round.
    /// The visitor's token only lets them stop waiting on a round another visitor started; one they started answers
    /// them. Either way the round is the cache's, so a visitor who leaves can't cut it off and leave the next to
    /// start it all again.
    /// </remarks>
    public async Task<NowReport?> ReportAsync(CancellationToken cancellationToken)
    {
        if (TryAnswerAtOnce(out var report, out var round, out bool another)) return report;

        return another ? await round.WaitAsync(cancellationToken) : await round;
    }

    /// <summary>
    /// The part of a visit decided behind the gate: the report to answer with at once, or the round to wait for and
    /// whether another visitor started it. A round is started here when the wait has run out.
    /// </summary>
    /// <remarks>
    /// Synchronous on purpose: a lock guards synchronous work only, so the async visit calls this between its awaits.
    /// </remarks>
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

    /// <summary>
    /// Starts a round unless one is already out, and gives back the one out. It runs only behind the gate, so no
    /// round starts once the cache is going, and the cache always knows the round it has to wait for.
    /// </summary>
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

    /// <summary>
    /// Marks the cache as going, so no round starts after, and stops the round out; it gives back that round to wait
    /// for. The second time it is asked there is nothing to stop.
    /// </summary>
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
    /// one. A round stopped that way ends there, with nothing logged and no wait set: the cache is going, and GitHub
    /// didn't fail. Every other failure is caught, a refusal, a server error, a network that is down, a timeout, an
    /// answer that isn't the JSON we read, or one nobody planned for: any of them sets the wait, so a failure costs
    /// one round in fifteen minutes and never one a visitor. The wait counts from the round's end, so a slow round
    /// can't leave a wait that has already run out.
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
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
            return;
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
