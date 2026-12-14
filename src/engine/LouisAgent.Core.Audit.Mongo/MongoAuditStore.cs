using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Mongo.Lines;
using LouisAgent.Core.Audit.Mongo.Messages;
using LouisAgent.Core.Audit.Mongo.Messages.Holes;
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
/// and the line is made again after the new end, until <c>Limits:Host:AuditLockTimeout</c> passes.
/// </remarks>
/// <seealso href="https://martinfowler.com/eaaCatalog/optimisticOfflineLock.html">Martin Fowler: Optimistic Offline Lock</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0144-auditable-tool-execution.md">ADR 0144: auditable tool execution</seealso>
public sealed class MongoAuditStore : IAuditStore
{
    /// <summary>The shortest write timeout an insert is given, since none at all would let it wait forever.</summary>
    private static readonly TimeSpan ShortestWrite = TimeSpan.FromMilliseconds(1);

    private readonly IMongoCollection<AuditLineDocument> _lines;
    private readonly MongoAuditWriter _writer;
    private readonly TimeProvider _clock;
    private readonly HostLimits _limits;

    /// <summary>Holds its parts; the lines' collection and its writer index are known to be there.</summary>
    private MongoAuditStore(string where, IMongoCollection<AuditLineDocument> lines, TimeProvider clock,
        HostLimits limits)
    {
        Where = where;
        _lines = lines;
        _writer = MongoAuditWriter.For(where);
        _clock = clock;
        _limits = limits;
    }

    /// <summary>The server, the database and the collection the lines are in, never the user or the password.</summary>
    public string Where { get; }

    /// <inheritdoc />
    public string Writer => _writer.Id;

    /// <summary>
    /// Only that the database acknowledged each write: what it does with the write beneath isn't ours to know.
    /// </summary>
    public AuditGuarantee Guarantee => AuditGuarantee.Acknowledged;

    /// <summary>
    /// The store at the address the settings name, in its database or else
    /// <see cref="MongoAuditOptions.DefaultDatabase"/>; lines the person's setup didn't make there stop it, naming
    /// what is missing and the setup's command. The host's limits say how long a line may look for its place.
    /// </summary>
    public static MongoAuditStore Create(MongoAuditOptions options, TimeProvider clock, HostLimits limits)
    {
        MongoUrl url = MongoUrl.Create(options.Url);
        string name = url.DatabaseName ?? MongoAuditOptions.DefaultDatabase;
        IMongoDatabase database = new MongoClient(url).GetDatabase(name);
        string where = PlaceOf(url, name);

        // Waited for here, as the host waits for the record to open, so no store starts on lines it can't keep.
        AuditIndexes.CheckAsync(database, where).GetAwaiter().GetResult();
        var lines = database.GetCollection<AuditLineDocument>(AuditLineDocument.Collection);
        return new MongoAuditStore(where, lines, clock, limits);
    }

    /// <inheritdoc />
    public Task AppendAsync(Func<ChainTip, AuditLine> lineAfter, CancellationToken cancellationToken) =>
        InTurnAsync(started => AppendAtTheEndAsync(lineAfter, started), cancellationToken);

    /// <summary>
    /// States this writer's claim once in the process, in its turn: a database's, naming no file system and asserting
    /// only an acknowledged write. It ends no gone writer's calls yet, so says none.
    /// </summary>
    public async Task<int> OpenAsync(Func<AuditEvent, ChainTip, AuditLine> lineOf,
        CancellationToken cancellationToken)
    {
        await InTurnAsync(started => ClaimAsync(lineOf, started), cancellationToken);
        return 0;
    }

    /// <summary>
    /// Waits for this writer's gate under the caller's token and the host's limit, the one wait a cancellation may end,
    /// then does the work, handing it when the wait began; a wait past the limit is refused.
    /// </summary>
    private async Task InTurnAsync(Func<long, Task> work, CancellationToken cancellationToken)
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
            throw TimedOut();
        }

        using (inside) await work(started);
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
    /// Makes the line after the end it reads and inserts it at the place after that end; when another writer took the
    /// place first, reads the new end and makes the line again, until the limit has passed.
    /// </summary>
    private async Task AppendAtTheEndAsync(Func<ChainTip, AuditLine> lineAfter, long started)
    {
        while (true)
        {
            AuditLine line = lineAfter(await EndAsync());
            TimeSpan left = _limits.AuditLockTimeout - _clock.GetElapsedTime(started);
            if (left <= TimeSpan.Zero) throw TimedOut();
            if (await TryInsertAsync(AuditLineDocument.Of(line), left)) return;
        }
    }

    /// <summary>
    /// The line with the highest place, read under a majority read, or the chain's start when there is none; one that
    /// doesn't read as a whole line stops the write, since nothing may follow it.
    /// </summary>
    private async Task<ChainTip> EndAsync()
    {
        AuditLineDocument? last = await _lines.WithReadConcern(ReadConcern.Majority)
            .Find(FilterDefinition<AuditLineDocument>.Empty).SortByDescending(document => document.Sequence).Limit(1)
            .FirstOrDefaultAsync();
        if (last is null) return ChainTip.Start;
        if (last.TryRead(out AuditLine? line, out EnvelopeProblem? problem)) return line.Tip;

        var notALine = new EndNotALineHoles(Where, last.Sequence, problem);
        throw new InvalidDataException(MessageText.Format(MongoAuditErrorMessage.EndNotALine, notALine));
    }

    /// <summary>
    /// Inserts the line under a majority, journaled write concern, bounded by the time left and by no caller's token;
    /// says false when another line already holds its place.
    /// </summary>
    private async Task<bool> TryInsertAsync(AuditLineDocument line, TimeSpan left)
    {
        TimeSpan timeout = left > ShortestWrite ? left : ShortestWrite;
        WriteConcern concern = WriteConcern.WMajority.With(journal: true, wTimeout: timeout);
        try
        {
            await _lines.WithWriteConcern(concern).InsertOneAsync(line);
            return true;
        }
        catch (MongoWriteException taken) when (taken.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    /// <summary>The refusal of a line that found no place at the end within the host's limit.</summary>
    private AuditUnavailableException TimedOut()
    {
        var timedOut = new AppendTimedOutHoles(Where, _limits.AuditLockTimeout);
        return new AuditUnavailableException(MessageText.Format(MongoAuditErrorMessage.AppendTimedOut, timedOut));
    }

    /// <summary>The store's place as a person would find it: the servers, the database and the collection.</summary>
    private static string PlaceOf(MongoUrl url, string database)
    {
        string scheme = url.Scheme == ConnectionStringScheme.MongoDBPlusSrv ? "mongodb+srv" : "mongodb";
        return $"{scheme}://{string.Join(',', url.Servers)}/{database}/{AuditLineDocument.Collection}";
    }
}
