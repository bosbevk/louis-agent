using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Mongo.Config;
using LouisAgent.Core.Audit.Mongo.Failures;
using LouisAgent.Core.Audit.Mongo.Lines;
using LouisAgent.Core.Audit.Mongo.Messages;
using LouisAgent.Core.Audit.Mongo.Messages.Holes;
using LouisAgent.Core.Audit.Mongo.Messages.Holes.Appends;
using LouisAgent.Core.Audit.Mongo.Rights;
using LouisAgent.Core.Audit.Mongo.Writers;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;
using MongoDB.Driver;
using MongoDB.Driver.Core.Configuration;

namespace LouisAgent.Core.Audit.Mongo;

/// <summary>
/// The audit record in a MongoDB or DocumentDB collection: one document per line, holding its exact bytes, its place
/// in the chain its <c>_id</c>, so two writers can never both hold one place and the chain can't fork.
/// </summary>
/// <remarks>
/// Optimistic Offline Lock: no transaction and no lock across processes. A line is made after the end the store reads
/// and inserted at the place after it; when another writer got there first, the insert is refused as a duplicate key,
/// and the line is made again after the new end, until <c>Limits:Host:AuditLockTimeout</c> passes. Idempotent
/// Consumer: an insert whose answer was lost is read back at its place, never guessed at. A writer is alive by its
/// lease, judged by the database's clock, so a writer alive but paused past its lease can be declared gone and its
/// later lines still land.
/// </remarks>
/// <seealso href="https://martinfowler.com/eaaCatalog/optimisticOfflineLock.html">Martin Fowler: Optimistic Offline Lock</seealso>
/// <seealso href="https://learn.microsoft.com/azure/architecture/patterns/idempotent-consumer">Microsoft: the Idempotent Consumer pattern</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0144-auditable-tool-execution.md">ADR 0144: auditable tool execution</seealso>
public sealed class MongoAuditStore : IAuditStore
{
    private readonly IMongoCollection<AuditLineDocument> _lines;
    private readonly MongoAuditWriter _writer;
    private readonly TimeProvider _clock;
    private readonly HostLimits _limits;
    private readonly AuditLinePlacer _placer;

    /// <summary>
    /// Holds its parts; the lines' collection and its writer index are known to be there, and its writer's lease begun.
    /// </summary>
    private MongoAuditStore(string where, IMongoCollection<AuditLineDocument> lines, MongoAuditWriter writer,
        TimeProvider clock, HostLimits limits)
    {
        Where = where;
        _lines = lines;
        _writer = writer;
        _clock = clock;
        _limits = limits;
        _placer = new AuditLinePlacer(where, lines, writer, clock, limits);
    }

    /// <summary>The server, the database and the collection the lines are in, never the user or the password.</summary>
    public string Where { get; }

    /// <inheritdoc />
    public string Writer => _writer.Id;

    /// <summary>
    /// Only that the database acknowledged each write: what it does with the write beneath isn't ours to know.
    /// </summary>
    public AuditGuarantee Guarantee => AuditGuarantee.Acknowledged;

    /// <summary>This process's writer of the collection, which every store of it in the process shares.</summary>
    internal MongoAuditWriter ProcessWriter => _writer;

    /// <summary>
    /// The store at the address the settings name, in its database or else
    /// <see cref="MongoAuditOptions.DefaultDatabase"/>; an address the driver can't read stops it naming only the key,
    /// a collection or index the person's setup didn't make there stops it naming what is missing and the setup's
    /// command, and rights beyond the store's are logged. The first store of the collection in the process makes its
    /// writer's document and begins renewing its lease before any line can name it, and the host's limits say how long
    /// a line may look for its place.
    /// </summary>
    public static MongoAuditStore Create(MongoAuditOptions options, TimeProvider clock, HostLimits limits)
    {
        // Asked first, since the driver's own refusal repeats the address, its password with it.
        if (!MongoAuditChecks.IsReadable(options.Url))
            throw new InvalidOperationException(MessageText.Format(MongoAuditErrorMessage.UrlUnreadable));
        MongoUrl url = MongoUrl.Create(options.Url);
        string name = url.DatabaseName ?? MongoAuditOptions.DefaultDatabase;
        IMongoDatabase database = new MongoClient(ClientSettingsFrom(url, limits)).GetDatabase(name);
        string where = PlaceOf(url, name);

        // Waited for here, as the host waits for the record to open, so no store starts on lines it can't keep.
        AuditIndexes.CheckAsync(database, where, WriterDocument.Collection).GetAwaiter().GetResult();
        StoreRights.SayAsync(database, where).GetAwaiter().GetResult();
        var lines = database.GetCollection<AuditLineDocument>(AuditLineDocument.Collection);
        var writers = database.GetCollection<WriterDocument>(WriterDocument.Collection);
        MongoAuditWriter writer = MongoAuditWriter.For(where,
            id => WriterLease.Create(writers, id, where, options.WriterLease, clock));
        return new MongoAuditStore(where, lines, writer, clock, limits);
    }

    /// <inheritdoc />
    public Task AppendAsync(Func<ChainTip, AuditLine> lineAfter, CancellationToken cancellationToken) =>
        RunInTurnAsync(started => AppendAtTheEndAsync(lineAfter, started), cancellationToken);

    /// <summary>
    /// In its turn, finds every gone writer's start with no end, writing nothing if a writer can't be told; then
    /// states this writer's claim once in the process, a database's, naming no file system and asserting only an
    /// acknowledged write; then ends each start found as unknown, in order, and says how many.
    /// </summary>
    public async Task<int> OpenAsync(Func<AuditEvent, ChainTip, AuditLine> lineOf,
        CancellationToken cancellationToken)
    {
        int ended = 0;
        await RunInTurnAsync(async _ => ended = await RecoverAsync(lineOf), cancellationToken);
        return ended;
    }

    /// <summary>
    /// Waits for this writer's gate under the caller's token and the host's limit, the one wait a cancellation may end,
    /// then does the work, handing it when the wait began; a wait past the limit is refused.
    /// </summary>
    private async Task RunInTurnAsync(Func<long, Task> work, CancellationToken cancellationToken)
    {
        long started = _clock.GetTimestamp();
        using var limit = new CancellationTokenSource(_limits.AuditLockTimeout, _clock);
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        IDisposable inside;
        try
        {
            inside = await _writer.Gate.EnterAsync(waiting.Token);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested &&
                                                 !cancellationToken.IsCancellationRequested)
        {
            throw _placer.TimedOut();
        }

        using (inside) await work(started);
    }

    /// <summary>
    /// Recovery inside the open's turn: every read and revocation first, then the claim, then each gone writer's open
    /// start's unknown end, each line with the host's limit of its own; each gone writer is marked settled only after.
    /// </summary>
    private async Task<int> RecoverAsync(Func<AuditEvent, ChainTip, AuditLine> lineOf)
    {
        MongoRecovery recovery = await MongoRecovery.FindAsync(_lines, Writer, Where, _limits.AuditLockTimeout, _clock);
        await ClaimAsync(lineOf, _clock.GetTimestamp());
        foreach (AuditEvent.ToolCall start in recovery.Abandoned)
        {
            AuditEvent.ToolCall end = start.UnknownEnd(_clock.GetUtcNow());
            await AppendAtTheEndAsync(tip => lineOf(end, tip), _clock.GetTimestamp());
        }

        await recovery.SettleAsync();
        return recovery.Abandoned.Count;
    }

    /// <summary>The claim's line, appended once per writer in the process, marked only once it is in.</summary>
    private async Task ClaimAsync(Func<AuditEvent, ChainTip, AuditLine> lineOf, long started)
    {
        if (_writer.Claimed) return;

        var claim = AuditEvent.WriterClaim.Of(_clock.GetUtcNow(), AuditStoreKind.Mongo, null, Guarantee);
        await AppendAtTheEndAsync(end => lineOf(claim, end), started);
        _writer.Claimed = true;
    }

    /// <summary>
    /// Makes the line after the end it reads and puts it at the place after that end; when another writer holds the
    /// place, reads the new end and makes the line again, until the limit has passed. A writer whose lease is lost
    /// refuses before each try.
    /// </summary>
    private async Task AppendAtTheEndAsync(Func<ChainTip, AuditLine> lineAfter, long started)
    {
        while (true)
        {
            _writer.Lease.EnsureHeld();
            AuditLine line = lineAfter(await ReadEndAsync(started));
            if (await _placer.TryPlaceAsync(AuditLineDocument.Of(line), started)) return;
        }
    }

    /// <summary>
    /// The line with the highest place, read under a majority read, or the chain's start when there is none. A read
    /// that runs out of time or fails refuses its one line, since no insert of it may still land; an end that isn't a
    /// whole line stops the record, since nothing may follow it.
    /// </summary>
    private async Task<ChainTip> ReadEndAsync(long started)
    {
        using CancellationTokenSource limit = _placer.LimitFrom(started);
        AuditLineDocument? last;
        try
        {
            last = await _lines.WithReadConcern(ReadConcern.Majority).Find(FilterDefinition<AuditLineDocument>.Empty)
                .SortByDescending(document => document.Sequence).Limit(1).FirstOrDefaultAsync(limit.Token);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested)
        {
            throw _placer.TimedOut();
        }
        catch (Exception unread) when (DatabaseFailure.ComesFromTheDatabase(unread))
        {
            throw EndUnread(unread);
        }

        if (last is null) return ChainTip.Start;
        if (last.TryRead(out AuditLine? line, out EnvelopeProblem? problem)) return line.Tip;

        var notALine = new EndNotALineHoles(Where, last.Sequence, problem);
        throw new InvalidDataException(MessageText.Format(MongoAuditErrorMessage.EndNotALine, notALine));
    }

    /// <summary>
    /// The refusal of a line whose end the database didn't give: out of time when the driver gave up waiting before
    /// the host's limit did, and otherwise for the driver's reason.
    /// </summary>
    private AuditUnavailableException EndUnread(Exception unread)
    {
        if (DatabaseFailure.RanOutOfTime(unread)) return _placer.TimedOut(unread);

        var endUnread = new EndUnreadHoles(Where, unread.Message);
        return new AuditUnavailableException(MessageText.Format(MongoAuditErrorMessage.EndUnread, endUnread), unread);
    }

    /// <summary>
    /// The client's settings from the address, whatever it says, with the driver's retried writes off, since a retry
    /// hides a lost answer from the store's read-back, and its socket timeout the host's limit, so an answer held
    /// longer counts as lost.
    /// </summary>
    private static MongoClientSettings ClientSettingsFrom(MongoUrl url, HostLimits limits)
    {
        MongoClientSettings settings = MongoClientSettings.FromUrl(url);
        settings.RetryWrites = false;
        settings.SocketTimeout = limits.AuditLockTimeout;
        return settings;
    }

    /// <summary>The store's place as a person would find it: the servers, the database and the collection.</summary>
    private static string PlaceOf(MongoUrl url, string database)
    {
        string scheme = url.Scheme == ConnectionStringScheme.MongoDBPlusSrv ? "mongodb+srv" : "mongodb";
        return $"{scheme}://{string.Join(',', url.Servers)}/{database}/{AuditLineDocument.Collection}";
    }
}
