using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Messages;
using LouisAgent.Core.Audit.Messages.Holes.Records;
using LouisAgent.Core.Audit.Mongo.Failures;
using LouisAgent.Core.Audit.Mongo.Lines;
using LouisAgent.Core.Audit.Mongo.Messages;
using LouisAgent.Core.Audit.Mongo.Messages.Holes.Recovery;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Recovery;
using LouisAgent.Core.Audit.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LouisAgent.Core.Audit.Mongo.Writers;

/// <summary>
/// Finds, at a store's open, the effects' starts with no end that gone writers left: a gone writer is one revoked, now
/// because its lease ended by the database's clock or before. Every other writer's document must read, or nothing is
/// done but the revocations; each gone writer's lines are read alone from after its checkpoint, and only when a start
/// there has no end of its own are the lines read on from it, to find an end any writer wrote.
/// </summary>
/// <remarks>
/// Idempotent Consumer with a checkpoint: a writer's checkpoint is raised only after its starts' unknown ends are in,
/// and the ends pair with their starts by operation, whoever wrote them, through core's
/// <see cref="OpenCalls{TPosition}"/>, so recovery that stops half-way ends nothing twice the next time.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/azure/architecture/patterns/idempotent-consumer">Microsoft: the Idempotent Consumer pattern</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0144-auditable-tool-execution.md">ADR 0144: auditable tool execution</seealso>
internal sealed class MongoRecovery
{
    /// <summary>The filters on a line's document.</summary>
    private static readonly FilterDefinitionBuilder<AuditLineDocument> Line = Builders<AuditLineDocument>.Filter;

    /// <summary>The filters on a writer's document, read whole.</summary>
    private static readonly FilterDefinitionBuilder<WriterDocument> Writer = Builders<WriterDocument>.Filter;

    /// <summary>The filters on a writer's document as it is, before it is known to read.</summary>
    private static readonly FilterDefinitionBuilder<BsonDocument> Document = Builders<BsonDocument>.Filter;

    /// <summary>The lines' collection, read under a majority read.</summary>
    private readonly IMongoCollection<AuditLineDocument> _lines;

    /// <summary>
    /// The writers' collection, read under a majority read and written under a majority, journaled write.
    /// </summary>
    private readonly IMongoCollection<WriterDocument> _writers;

    /// <summary>The writer that opens, which never recovers itself.</summary>
    private readonly string _self;

    /// <summary>Where the record is kept, as the refusals name it.</summary>
    private readonly string _where;

    /// <summary>The last of each gone writer's lines read, its checkpoint once its starts are ended.</summary>
    private readonly Dictionary<string, long> _readThrough = new(StringComparer.Ordinal);

    /// <summary>How long the reads, and then the checkpoints, may take, by the store's clock.</summary>
    private readonly TimeSpan _wait;

    /// <summary>The store's clock, which ends a wait that runs past the limit.</summary>
    private readonly TimeProvider _clock;

    /// <summary>
    /// Holds the collections, read under a majority read and written under a majority, journaled write.
    /// </summary>
    private MongoRecovery(IMongoCollection<AuditLineDocument> lines, string self, string where, TimeSpan wait,
        TimeProvider clock)
    {
        var concern = WriteConcern.WMajority.With(journal: true, wTimeout: wait);
        _lines = lines.WithReadConcern(ReadConcern.Majority);
        _writers = lines.Database.GetCollection<WriterDocument>(WriterDocument.Collection)
            .WithReadConcern(ReadConcern.Majority).WithWriteConcern(concern);
        _self = self;
        _where = where;
        _wait = wait;
        _clock = clock;
    }

    /// <summary>When a writer's lease ends, as the server works it out from the writer's document.</summary>
    private static BsonDocument LeaseEnd => new("$add", new BsonArray
    {
        $"${WriterDocument.RenewedAtField}",
        $"${WriterDocument.LeaseField}"
    });

    /// <summary>The gone writers' starts with no end, in the order they were written.</summary>
    public IReadOnlyList<AuditEvent.ToolCall> Abandoned { get; private set; } = [];

    /// <summary>
    /// Waits out the longest lease another writer not yet revoked still holds, so a writer that died just before is
    /// gone by then; then reads every other writer, revokes each whose lease has ended, and finds the open starts of
    /// every revoked one, writing no line, each read within the host's limit by the store's clock.
    /// </summary>
    public static async Task<MongoRecovery> FindAsync(IMongoCollection<AuditLineDocument> lines, string self,
        string where, TimeSpan wait, TimeProvider clock)
    {
        var recovery = new MongoRecovery(lines, self, where, wait, clock);
        TimeSpan held = await recovery.WithinTheLimitAsync(recovery.MeasureLongestLeaseLeftAsync);
        if (held > TimeSpan.Zero) await Task.Delay(held, clock);
        recovery.Abandoned = await recovery.WithinTheLimitAsync(recovery.RevokeAndFindAsync);
        return recovery;
    }

    /// <summary>
    /// Raises each gone writer's checkpoint to the last of its lines read, never lowering it, once their starts' ends
    /// are in; within a limit of its own, past which the record stops, since the ends are already in.
    /// </summary>
    public async Task SettleAsync()
    {
        using var limit = new CancellationTokenSource(_wait, _clock);
        try
        {
            foreach ((string writer, long through) in _readThrough)
            {
                await _writers.UpdateOneAsync(Writer.Eq(document => document.Id, writer),
                    Builders<WriterDocument>.Update.Max(document => document.SettledThrough, through),
                    cancellationToken: limit.Token);
            }
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested)
        {
            // The ends are written, so this stops the record rather than refuse as if nothing were.
            var notRaised = new CheckpointsNotRaisedHoles(_where, _wait);
            throw new TimeoutException(MessageText.Format(MongoAuditErrorMessage.CheckpointsNotRaised, notRaised));
        }
    }

    /// <summary>
    /// The work within the host's limit by the store's clock. When it runs out of time, or the database fails, the open
    /// is refused with no line written, since which writers are gone or which of their calls are open is then unknown;
    /// a revocation may have landed, and is safe to make again.
    /// </summary>
    private async Task<T> WithinTheLimitAsync<T>(Func<CancellationToken, Task<T>> work)
    {
        using var limit = new CancellationTokenSource(_wait, _clock);
        try
        {
            return await work(limit.Token);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested)
        {
            throw TimedOut();
        }
        catch (Exception failure) when (DatabaseFailure.ComesFromTheDatabase(failure))
        {
            throw DatabaseFailure.RanOutOfTime(failure) ? TimedOut(failure) : Failed(failure);
        }
    }

    /// <summary>
    /// The refusal of an open whose reads weren't answered in time, with the driver's error when it was the driver that
    /// gave up.
    /// </summary>
    private AuditUnavailableException TimedOut(Exception? gaveUp = null)
    {
        var timedOut = new RecoveryTimedOutHoles(_where, _wait);
        return new AuditUnavailableException(MessageText.Format(MongoAuditErrorMessage.RecoveryTimedOut, timedOut),
            gaveUp);
    }

    /// <summary>The refusal of an open the database failed, for the driver's reason.</summary>
    private AuditUnavailableException Failed(Exception failure)
    {
        var failed = new RecoveryFailedHoles(_where, failure.Message);
        return new AuditUnavailableException(MessageText.Format(MongoAuditErrorMessage.RecoveryFailed, failed),
            failure);
    }

    /// <summary>
    /// How long the longest lease of the other writers not yet revoked still runs, by the database's clock, never more
    /// than the longest lease any of them holds; none when none runs. A document that doesn't read stops it first.
    /// </summary>
    private async Task<TimeSpan> MeasureLongestLeaseLeftAsync(CancellationToken limit)
    {
        List<WriterDocument> live = await ReadOtherWritersAsync(Document.Eq(WriterDocument.RevokedField, false), limit);
        if (live.Count == 0) return TimeSpan.Zero;

        var leftOf = new BsonDocument("left", new BsonDocument("$subtract", new BsonArray
        {
            LeaseEnd,
            "$$NOW"
        }));
        var others = Writer.Ne(writer => writer.Id, _self) & Writer.Eq(writer => writer.Revoked, false);
        BsonDocument? left = await _writers.Aggregate().Match(others).Project(leftOf)
            .Sort(new BsonDocument("left", -1)).Limit(1).FirstOrDefaultAsync(limit);
        double runs = Math.Min(left?["left"].ToDouble() ?? 0, live.Max(writer => writer.LeaseMs));
        return runs > 0 ? TimeSpan.FromMilliseconds(runs) : TimeSpan.Zero;
    }

    /// <summary>
    /// Reads every other writer, revokes each whose lease has ended, and finds the open starts of every revoked one,
    /// writing no line; a writer's document or a line that doesn't read stops it, naming which.
    /// </summary>
    private async Task<IReadOnlyList<AuditEvent.ToolCall>> RevokeAndFindAsync(CancellationToken limit)
    {
        await ReadOtherWritersAsync(Document.Empty, limit);
        await RevokeEndedAsync(limit);
        List<WriterDocument> revoked =
            await ReadOtherWritersAsync(Document.Eq(WriterDocument.RevokedField, true), limit);
        return await FindOpenStartsAsync(revoked, limit);
    }

    /// <summary>
    /// Every other writer the filter names, each document read as it is and then whole, or the refusal naming one
    /// that doesn't read.
    /// </summary>
    private async Task<List<WriterDocument>> ReadOtherWritersAsync(FilterDefinition<BsonDocument> which,
        CancellationToken limit)
    {
        IMongoCollection<BsonDocument> raw = _writers.Database.GetCollection<BsonDocument>(WriterDocument.Collection)
            .WithReadConcern(ReadConcern.Majority);
        List<WriterDocument> read = [];
        foreach (BsonDocument document in await raw.Find(Document.Ne("_id", _self) & which).ToListAsync(limit))
        {
            if (!WriterDocument.TryRead(document, out WriterDocument? writer)) throw Unreadable(document);
            read.Add(writer);
        }

        return read;
    }

    /// <summary>
    /// Revokes every other writer not yet revoked whose renewal and lease end before the database's own now.
    /// </summary>
    private Task RevokeEndedAsync(CancellationToken limit)
    {
        var beforeNow = new BsonDocument("$expr", new BsonDocument("$lt", new BsonArray
        {
            LeaseEnd,
            "$$NOW"
        }));
        var ended = Writer.Ne(writer => writer.Id, _self) & Writer.Eq(writer => writer.Revoked, false) &
                    new BsonDocumentFilterDefinition<WriterDocument>(beforeNow);
        return _writers.UpdateManyAsync(ended, Builders<WriterDocument>.Update.Set(writer => writer.Revoked, true),
            cancellationToken: limit);
    }

    /// <summary>
    /// The revoked writers' starts that no line after them ends: each one's own lines from after its checkpoint first,
    /// and only for a start with no end there, every line on from the oldest of them.
    /// </summary>
    private async Task<IReadOnlyList<AuditEvent.ToolCall>> FindOpenStartsAsync(List<WriterDocument> revoked,
        CancellationToken limit)
    {
        Dictionary<string, long> unended = new(StringComparer.Ordinal);
        foreach (WriterDocument writer in revoked)
        {
            OpenCalls<long> own = new();
            var after = Line.Eq(line => line.Writer, writer.Id) & Line.Gt(line => line.Sequence,
                writer.SettledThrough ?? 0);
            var throughTheWriterIndex = new FindOptions { Hint = AuditIndexes.WriterIndex };
            foreach (AuditLineDocument line in await _lines.Find(after, throughTheWriterIndex)
                         .SortBy(line => line.Sequence).ToListAsync(limit))
            {
                own.Read(RecordOf(line), line.Sequence);
                _readThrough[writer.Id] = line.Sequence;
            }

            foreach ((AuditEvent.ToolCall start, long place) in own.Starts) unended[start.Operation] = place;
        }

        if (unended.Count == 0) return [];

        // Another writer may have ended a start already, as recovery that stopped before its checkpoint leaves it.
        OpenCalls<long> all = new();
        var onFromTheOldest = Line.Gte(line => line.Sequence, unended.Values.Min());
        using IAsyncCursor<AuditLineDocument> cursor =
            await _lines.Find(onFromTheOldest).SortBy(line => line.Sequence).ToCursorAsync(limit);
        await cursor.ForEachAsync(line => all.Read(RecordOf(line), line.Sequence), limit);
        return [.. all.Starts.Select(open => open.Start).Where(start => unended.ContainsKey(start.Operation))];
    }

    /// <summary>A line's record, read strictly, or the refusal naming the line and why it doesn't read.</summary>
    private AuditEvent RecordOf(AuditLineDocument document)
    {
        if (!document.TryRead(out AuditLine? line, out EnvelopeProblem? problem))
            throw RecordUnreadable(document.Sequence, $"{problem}");
        if (!AuditEventReader.TryRead(line.RecordBytes, out AuditEvent? record, out string? reason))
            throw RecordUnreadable(document.Sequence, reason);
        return record;
    }

    /// <summary>The refusal of a line whose record recovery can't read, which writes nothing.</summary>
    private AuditUnavailableException RecordUnreadable(long sequence, string reason)
    {
        var unreadable = new RecordUnreadableHoles(_where, sequence, reason);
        return new AuditUnavailableException(MessageText.Format(AuditErrorMessage.RecordUnreadable, unreadable));
    }

    /// <summary>The refusal of a writer's document that doesn't read as a lease, which writes nothing.</summary>
    private AuditUnavailableException Unreadable(BsonDocument document)
    {
        var unreadable = new WriterUnreadableHoles(_where, $"{document.GetValue("_id", BsonNull.Value)}");
        return new AuditUnavailableException(MessageText.Format(MongoAuditErrorMessage.WriterUnreadable, unreadable));
    }
}
