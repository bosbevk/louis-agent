using LouisAgent.Core.Audit.Mongo.Lines;
using LouisAgent.Core.Audit.Mongo.Writers;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof;

/// <summary>
/// The audit record's two collections as the tests use them: their names and fields, the store's own where it has
/// them, a line, and the writer index the person's setup makes.
/// </summary>
internal static class AuditCollections
{
    /// <summary>The collection that holds the record's lines, each line's place in the chain its <c>_id</c>.</summary>
    internal const string LinesCollection = AuditLineDocument.Collection;

    /// <summary>The collection that holds one document per writer, its lease.</summary>
    internal const string WritersCollection = WriterDocument.Collection;

    /// <summary>The writer a line names.</summary>
    internal const string Writer = AuditLineDocument.WriterField;

    /// <summary>A line's exact bytes, as a UTF-8 string.</summary>
    internal const string Text = AuditLineDocument.LineField;

    /// <summary>When a writer last renewed its lease, by the server's clock.</summary>
    internal const string RenewedAt = WriterDocument.RenewedAtField;

    /// <summary>How long a writer's lease lasts after its renewal, in milliseconds.</summary>
    internal const string LeaseMs = WriterDocument.LeaseField;

    /// <summary>Whether another writer has declared this one gone.</summary>
    internal const string Revoked = WriterDocument.RevokedField;

    /// <summary>The last of a writer's lines recovery has settled.</summary>
    internal const string SettledThrough = WriterDocument.SettledThroughField;

    internal static readonly FilterDefinitionBuilder<BsonDocument> Filter = Builders<BsonDocument>.Filter;
    internal static readonly UpdateDefinitionBuilder<BsonDocument> Update = Builders<BsonDocument>.Update;
    internal static readonly SortDefinitionBuilder<BsonDocument> Sort = Builders<BsonDocument>.Sort;

    /// <summary>A line of the record at a place in the chain, naming its writer.</summary>
    internal static BsonDocument Line(string writer, long place) =>
        new() { { "_id", place }, { Writer, writer }, { Text, $"line {place}" } };

    /// <summary>The lines' collection with the writer index the person's setup makes.</summary>
    internal static async Task<IMongoCollection<BsonDocument>> LinesWithWriterIndexAsync(IMongoDatabase database)
    {
        IMongoCollection<BsonDocument> lines = database.GetCollection<BsonDocument>(LinesCollection);
        var index = Builders<BsonDocument>.IndexKeys.Ascending(Writer).Ascending("_id");
        await lines.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(index));
        return lines;
    }
}
