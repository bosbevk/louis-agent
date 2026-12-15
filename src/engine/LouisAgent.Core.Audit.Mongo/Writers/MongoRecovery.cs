using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Messages;
using LouisAgent.Core.Audit.Messages.Holes.Records;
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
/// The ends pair with their starts by operation, whoever wrote them, through core's <see cref="OpenCalls{TPosition}"/>,
/// as the file store's recovery pairs them; a writer's checkpoint is raised only after its starts' unknown ends are in,
/// so recovery that stops half-way ends nothing twice the next time.
/// </remarks>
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

    /// <summary>The writers' collection, read under a majority read and written under a majority, journaled write.</summary>
    private readonly IMongoCollection<WriterDocument> _writers;

    /// <summary>The writer that opens, which never recovers itself.</summary>
    private readonly string _self;

    /// <summary>Where the record is kept, as the refusals name it.</summary>
    private readonly string _where;

    /// <summary>The last of each gone writer's lines read, its checkpoint once its starts are ended.</summary>
    private readonly Dictionary<string, long> _readThrough = new(StringComparer.Ordinal);

    /// <summary>Holds the collections, read under a majority read and written under a majority, journaled write.</summary>
    private MongoRecovery(IMongoCollection<AuditLineDocument> lines, string self, string where, TimeSpan wait)
    {
        var concern = WriteConcern.WMajority.With(journal: true, wTimeout: wait);
        _lines = lines.WithReadConcern(ReadConcern.Majority);
        _writers = lines.Database.GetCollection<WriterDocument>(WriterDocument.Collection)
            .WithReadConcern(ReadConcern.Majority).WithWriteConcern(concern);
        _self = self;
        _where = where;
    }

    /// <summary>The gone writers' starts with no end, in the order they were written.</summary>
    public IReadOnlyList<AuditEvent.ToolCall> Abandoned { get; private set; } = [];

    /// <summary>
    /// Reads every other writer, revokes each whose lease has ended, and finds the open starts of every revoked one,
    /// writing no line; a writer's document or a line that doesn't read stops it, naming which. A write waits at most
    /// as long as the host's limit says.
    /// </summary>
    public static async Task<MongoRecovery> FindAsync(IMongoCollection<AuditLineDocument> lines, string self,
        string where, TimeSpan wait)
    {
        var recovery = new MongoRecovery(lines, self, where, wait);
        await recovery.OthersAsync(Document.Empty);
        await recovery.RevokeEndedAsync();
        List<WriterDocument> revoked = await recovery.OthersAsync(Document.Eq(WriterDocument.RevokedField, true));
        recovery.Abandoned = await recovery.OpenStartsAsync(revoked);
        return recovery;
    }

    /// <summary>
    /// Raises each gone writer's checkpoint to the last of its lines read, never lowering it, once their starts' ends
    /// are in.
    /// </summary>
    public async Task SettleAsync()
    {
        foreach ((string writer, long through) in _readThrough)
        {
            await _writers.UpdateOneAsync(Writer.Eq(document => document.Id, writer),
                Builders<WriterDocument>.Update.Max(document => document.SettledThrough, through));
        }
    }

    /// <summary>
    /// Every other writer the filter names, each document read as it is and then whole, or the refusal naming one
    /// that doesn't read.
    /// </summary>
    private async Task<List<WriterDocument>> OthersAsync(FilterDefinition<BsonDocument> which)
    {
        IMongoCollection<BsonDocument> raw = _writers.Database.GetCollection<BsonDocument>(WriterDocument.Collection)
            .WithReadConcern(ReadConcern.Majority);
        List<WriterDocument> read = [];
        foreach (BsonDocument document in await raw.Find(Document.Ne("_id", _self) & which).ToListAsync())
        {
            if (!WriterDocument.TryRead(document, out WriterDocument? writer)) throw Unreadable(document);
            read.Add(writer);
        }

        return read;
    }

    /// <summary>
    /// Revokes every other writer not yet revoked whose renewal and lease end before the database's own now.
    /// </summary>
    private Task RevokeEndedAsync()
    {
        var leaseEnd = new BsonDocument("$add",
            new BsonArray { $"${WriterDocument.RenewedAtField}", $"${WriterDocument.LeaseField}" });
        var beforeNow = new BsonDocument("$expr", new BsonDocument("$lt", new BsonArray { leaseEnd, "$$NOW" }));
        var ended = Writer.Ne(writer => writer.Id, _self) & Writer.Eq(writer => writer.Revoked, false) &
                    new BsonDocumentFilterDefinition<WriterDocument>(beforeNow);
        return _writers.UpdateManyAsync(ended, Builders<WriterDocument>.Update.Set(writer => writer.Revoked, true));
    }

    /// <summary>
    /// The revoked writers' starts that no line after them ends: each one's own lines from after its checkpoint first,
    /// and only for a start with no end there, every line on from the oldest of them.
    /// </summary>
    private async Task<IReadOnlyList<AuditEvent.ToolCall>> OpenStartsAsync(List<WriterDocument> revoked)
    {
        Dictionary<string, long> unended = new(StringComparer.Ordinal);
        foreach (WriterDocument writer in revoked)
        {
            OpenCalls<long> own = new();
            var after = Line.Eq(line => line.Writer, writer.Id) & Line.Gt(line => line.Sequence,
                writer.SettledThrough ?? 0);
            var throughTheWriterIndex = new FindOptions { Hint = AuditIndexes.WriterIndex };
            foreach (AuditLineDocument line in await _lines.Find(after, throughTheWriterIndex)
                         .SortBy(line => line.Sequence).ToListAsync())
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
            await _lines.Find(onFromTheOldest).SortBy(line => line.Sequence).ToCursorAsync();
        await cursor.ForEachAsync(line => all.Read(RecordOf(line), line.Sequence));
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
