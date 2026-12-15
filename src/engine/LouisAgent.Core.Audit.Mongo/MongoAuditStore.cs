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
    /// <summary>The shortest write timeout an insert is given, since none at all would let it wait forever.</summary>
    private static readonly TimeSpan ShortestWrite = TimeSpan.FromMilliseconds(1);

    private readonly IMongoCollection<AuditLineDocument> _lines;
    private readonly MongoAuditWriter _writer;
    private readonly TimeProvider _clock;
    private readonly HostLimits _limits;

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
    /// <see cref="MongoAuditOptions.DefaultDatabase"/>; lines the person's setup didn't make there stop it, naming
    /// what is missing and the setup's command. The first store of the collection in the process makes its writer's
    /// document and begins renewing its lease, before any line can name it. The host's limits say how long a line may
    /// look for its place.
    /// </summary>
    public static MongoAuditStore Create(MongoAuditOptions options, TimeProvider clock, HostLimits limits)
    {
        MongoUrl url = MongoUrl.Create(options.Url);
        string name = url.DatabaseName ?? MongoAuditOptions.DefaultDatabase;
        IMongoDatabase database = new MongoClient(ClientSettingsFrom(url)).GetDatabase(name);
        string where = PlaceOf(url, name);

        // Waited for here, as the host waits for the record to open, so no store starts on lines it can't keep.
        AuditIndexes.CheckAsync(database, where).GetAwaiter().GetResult();
        var lines = database.GetCollection<AuditLineDocument>(AuditLineDocument.Collection);
        var writers = database.GetCollection<WriterDocument>(WriterDocument.Collection);
        MongoAuditWriter writer = MongoAuditWriter.For(where,
            id => WriterLease.Begin(writers, id, where, options.WriterLease, clock));
        return new MongoAuditStore(where, lines, writer, clock, limits);
    }

    /// <inheritdoc />
    public Task AppendAsync(Func<ChainTip, AuditLine> lineAfter, CancellationToken cancellationToken) =>
        InTurnAsync(started => AppendAtTheEndAsync(lineAfter, started), cancellationToken);

    /// <summary>
    /// In its turn, finds every gone writer's start with no end, writing nothing if a writer can't be told; then
    /// states this writer's claim once in the process, a database's, naming no file system and asserting only an
    /// acknowledged write; then ends each start found as unknown, in order, and says how many.
    /// </summary>
    public async Task<int> OpenAsync(Func<AuditEvent, ChainTip, AuditLine> lineOf,
        CancellationToken cancellationToken)
    {
        int ended = 0;
        await InTurnAsync(async _ => ended = await RecoverAsync(lineOf), cancellationToken);
        return ended;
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

    /// <summary>
    /// Recovery inside the open's turn: every read and revocation first, then the claim, then each gone writer's open
    /// start's unknown end, each line with the host's limit of its own; each gone writer is marked settled only after.
    /// </summary>
    private async Task<int> RecoverAsync(Func<AuditEvent, ChainTip, AuditLine> lineOf)
    {
        MongoRecovery recovery = await MongoRecovery.FindAsync(_lines, Writer, Where, _limits.AuditLockTimeout);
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
            AuditLine line = lineAfter(await EndAsync());
            if (await TryPlaceAsync(AuditLineDocument.Of(line), started)) return;
        }
    }

    /// <summary>
    /// Inserts the line at its place and says whether it is there. An insert whose answer was lost is read back at
    /// its place: the line's own bytes there are written, another line means the place is taken, and nothing there
    /// means the same bytes go in again. Each insert waits on the limit, then on the writer's lease.
    /// </summary>
    /// <remarks>Idempotent Consumer: the line's place and its bytes are its key.</remarks>
    private async Task<bool> TryPlaceAsync(AuditLineDocument line, long started)
    {
        bool answerLost = false;
        while (true)
        {
            // Nothing of this line is at its place yet, as far as the store last knew, so a refusal leaves no part.
            TimeSpan left = TimeLeft(started);
            if (left <= TimeSpan.Zero) throw TimedOut();
            _writer.Lease.EnsureHeld();

            InsertAnswer answer = await InsertAsync(line, left);
            if (answer == InsertAnswer.Written) return true;
            if (answer == InsertAnswer.PlaceTaken && !answerLost) return false;

            answerLost = true;
            AuditLineDocument? there = await ReadBackAsync(line.Sequence, started);
            if (there is not null) return string.Equals(there.Line, line.Line, StringComparison.Ordinal);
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
    /// Inserts the line under a majority, journaled write concern, bounded by the time left and by no caller's token,
    /// and says whether it went in, another line holds its place, or the answer was lost.
    /// </summary>
    private async Task<InsertAnswer> InsertAsync(AuditLineDocument line, TimeSpan left)
    {
        TimeSpan timeout = left > ShortestWrite ? left : ShortestWrite;
        WriteConcern concern = WriteConcern.WMajority.With(journal: true, wTimeout: timeout);
        try
        {
            await _lines.WithWriteConcern(concern).InsertOneAsync(line);
            return InsertAnswer.Written;
        }
        catch (MongoWriteException taken) when (taken.WriteError is { Category: ServerErrorCategory.DuplicateKey })
        {
            return InsertAnswer.PlaceTaken;
        }
        catch (Exception failure) when (MayHaveLanded(failure))
        {
            return InsertAnswer.Lost;
        }
    }

    /// <summary>
    /// The line at a place, read under a majority read, or none; asked again while the server can't be reached, and
    /// when it can't be read within the limit the record stops, since whether the line is there is unknown.
    /// </summary>
    private async Task<AuditLineDocument?> ReadBackAsync(long sequence, long started)
    {
        TimeSpan left = TimeLeft(started);
        using var limit = new CancellationTokenSource(left > TimeSpan.Zero ? left : TimeSpan.Zero, _clock);
        while (true)
        {
            try
            {
                return await _lines.WithReadConcern(ReadConcern.Majority)
                    .Find(document => document.Sequence == sequence).FirstOrDefaultAsync(limit.Token);
            }
            catch (OperationCanceledException unread) when (limit.IsCancellationRequested)
            {
                var notReadBack = new LineNotReadBackHoles(Where, sequence, _limits.AuditLockTimeout);
                throw new TimeoutException(MessageText.Format(MongoAuditErrorMessage.LineNotReadBack, notReadBack),
                    unread);
            }
            catch (Exception unreachable) when (unreachable is MongoConnectionException or TimeoutException)
            {
                // The server is still out of reach; asked again until the limit ends the wait.
            }
        }
    }

    /// <summary>
    /// Whether an insert that failed may still have been made: its connection dropped, its time ran out, or its write
    /// concern wasn't met, which MongoDB says leaves a write that was made in place.
    /// </summary>
    private static bool MayHaveLanded(Exception failure) =>
        failure is MongoConnectionException or TimeoutException or MongoWriteConcernException
            or MongoWriteException { WriteError: null, WriteConcernError: not null };

    /// <summary>What is left of the host's limit since the turn's wait began.</summary>
    private TimeSpan TimeLeft(long started) => _limits.AuditLockTimeout - _clock.GetElapsedTime(started);

    /// <summary>The refusal of a line that found no place at the end within the host's limit.</summary>
    private AuditUnavailableException TimedOut()
    {
        var timedOut = new AppendTimedOutHoles(Where, _limits.AuditLockTimeout);
        return new AuditUnavailableException(MessageText.Format(MongoAuditErrorMessage.AppendTimedOut, timedOut));
    }

    /// <summary>
    /// The client's settings from the address, with the driver's retried writes off whatever it says: a retry hides a
    /// lost answer from the store, whose own read-back is the one rule on every engine.
    /// </summary>
    private static MongoClientSettings ClientSettingsFrom(MongoUrl url)
    {
        MongoClientSettings settings = MongoClientSettings.FromUrl(url);
        settings.RetryWrites = false;
        return settings;
    }

    /// <summary>The store's place as a person would find it: the servers, the database and the collection.</summary>
    private static string PlaceOf(MongoUrl url, string database)
    {
        string scheme = url.Scheme == ConnectionStringScheme.MongoDBPlusSrv ? "mongodb+srv" : "mongodb";
        return $"{scheme}://{string.Join(',', url.Servers)}/{database}/{AuditLineDocument.Collection}";
    }

    /// <summary>What the database's answer to an insert says of the line.</summary>
    private enum InsertAnswer
    {
        /// <summary>The line went in at its place.</summary>
        Written,

        /// <summary>Another line already holds its place.</summary>
        PlaceTaken,

        /// <summary>The answer was lost, so whether the line went in is unknown.</summary>
        Lost,
    }
}
