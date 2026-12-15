using System.Diagnostics.CodeAnalysis;
using LouisAgent.Core.Audit.Files;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Attributes;

namespace LouisAgent.Core.Audit.Mongo.Writers;

/// <summary>
/// One writer of the audit record as its collection keeps it: its id, when it last renewed its lease by the database's
/// clock, how long its lease lasts, whether another writer has declared it gone, and the last of its lines recovery
/// has settled.
/// </summary>
/// <param name="Id">The writer's id, which every line it appends names.</param>
/// <param name="RenewedAt">When it last renewed its lease, set only by the database's own clock.</param>
/// <param name="LeaseMs">How long its lease lasts after each renewal, in milliseconds, as its own settings say.</param>
/// <param name="Revoked">Whether another writer has declared it gone; once set, it is never cleared.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0048-mongo-through-records.md">ADR 0048: MongoDB goes through records</seealso>
internal sealed record WriterDocument(
    [property: BsonId] string Id,
    [property: BsonElement(WriterDocument.RenewedAtField)] DateTime RenewedAt,
    [property: BsonElement(WriterDocument.LeaseField)] long LeaseMs,
    [property: BsonElement(WriterDocument.RevokedField)] bool Revoked)
{
    /// <summary>The collection the format's writers are kept in, beside its lines.</summary>
    public const string Collection = $"{AuditFormat.Folder}.writers";

    /// <summary>The field that says when the writer last renewed its lease.</summary>
    public const string RenewedAtField = "renewedAt";

    /// <summary>The field that says how long the writer's lease lasts, in milliseconds.</summary>
    public const string LeaseField = "leaseMs";

    /// <summary>The field that says whether another writer has declared this one gone.</summary>
    public const string RevokedField = "revoked";

    /// <summary>The field that holds the last of the writer's lines recovery has settled.</summary>
    public const string SettledThroughField = "settledThrough";

    /// <summary>
    /// The place of the last of this writer's lines recovery has read and settled, so the next recovery reads on from
    /// after it; none until a recovery has.
    /// </summary>
    [BsonElement(SettledThroughField)]
    [BsonIgnoreIfNull]
    public long? SettledThrough { get; init; }

    /// <summary>
    /// Reads a writer's document, or says it doesn't read as one: its renewal a date, its lease a number and its
    /// revocation a yes or no, each there.
    /// </summary>
    public static bool TryRead(BsonDocument document, [NotNullWhen(true)] out WriterDocument? writer)
    {
        writer = null;
        bool whole = document.TryGetValue(RenewedAtField, out BsonValue renewedAt) && renewedAt.IsValidDateTime
                     && document.TryGetValue(LeaseField, out BsonValue lease) && lease.IsNumeric
                     && document.TryGetValue(RevokedField, out BsonValue revoked) && revoked.IsBoolean;
        if (!whole) return false;

        try
        {
            writer = BsonSerializer.Deserialize<WriterDocument>(document);
            return true;
        }
        catch (Exception unread) when (unread is FormatException or BsonException)
        {
            return false;
        }
    }
}
