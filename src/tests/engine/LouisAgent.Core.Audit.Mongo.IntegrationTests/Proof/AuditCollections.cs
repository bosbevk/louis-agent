using MongoDB.Bson;
using MongoDB.Driver;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof;

/// <summary>
/// The audit record's two collections as the proofs use them: their names and fields, a line, the writer index the
/// person's setup makes, and the two reads the store's start check makes to know the setup ran.
/// </summary>
internal static class AuditCollections
{
    /// <summary>The collection that holds the record's lines, each line's place in the chain its <c>_id</c>.</summary>
    internal const string Lines = "format-4.lines";

    /// <summary>The collection that holds one document per writer, its lease.</summary>
    internal const string Writers = "format-4.writers";

    /// <summary>The writer a line names.</summary>
    internal const string Writer = "writer";

    /// <summary>A line's exact bytes, as a UTF-8 string.</summary>
    internal const string Text = "line";

    /// <summary>When a writer last renewed its lease, by the server's clock.</summary>
    internal const string RenewedAt = "renewedAt";

    /// <summary>How long a writer's lease lasts after its renewal, in milliseconds.</summary>
    internal const string LeaseMs = "leaseMs";

    /// <summary>Whether another writer has declared this one gone.</summary>
    internal const string Revoked = "revoked";

    /// <summary>The name the server gives the index on the writer and the line's place.</summary>
    internal const string WriterIndex = "writer_1__id_1";

    internal static readonly FilterDefinitionBuilder<BsonDocument> Filter = Builders<BsonDocument>.Filter;
    internal static readonly UpdateDefinitionBuilder<BsonDocument> Update = Builders<BsonDocument>.Update;
    internal static readonly SortDefinitionBuilder<BsonDocument> Sort = Builders<BsonDocument>.Sort;

    /// <summary>A line of the record at a place in the chain, naming its writer.</summary>
    internal static BsonDocument Line(string writer, long place) =>
        new() { { "_id", place }, { Writer, writer }, { Text, $"line {place}" } };

    /// <summary>The lines' collection with the writer index the person's setup makes.</summary>
    internal static async Task<IMongoCollection<BsonDocument>> LinesWithWriterIndexAsync(IMongoDatabase database)
    {
        IMongoCollection<BsonDocument> lines = database.GetCollection<BsonDocument>(Lines);
        var index = Builders<BsonDocument>.IndexKeys.Ascending(Writer).Ascending("_id");
        await lines.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(index));
        return lines;
    }

    /// <summary>At most one line, found through the writer index named by its name, as the start check asks.</summary>
    internal static Task<List<BsonDocument>> FindThroughTheWriterIndexAsync(
        IMongoCollection<BsonDocument> lines) =>
        lines.Find(Filter.Empty, new FindOptions { Hint = WriterIndex }).Limit(1).ToListAsync();

    /// <summary>
    /// The lines' collection's name if the database holds it and the caller may see it, else nothing; the driver asks
    /// for names only.
    /// </summary>
    internal static async Task<List<string>> ListTheLinesAsync(IMongoDatabase database)
    {
        var options = new ListCollectionNamesOptions
        {
            Filter = new BsonDocument("name", Lines),
            AuthorizedCollections = true
        };
        return await (await database.ListCollectionNamesAsync(options)).ToListAsync();
    }
}
