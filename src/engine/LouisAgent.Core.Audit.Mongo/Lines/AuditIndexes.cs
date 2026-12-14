using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Mongo.Messages;
using LouisAgent.Core.Audit.Mongo.Messages.Holes;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LouisAgent.Core.Audit.Mongo.Lines;

/// <summary>
/// The store's start check: the lines' collection and its writer index are there, made by the person's setup, or the
/// store won't start, naming what is missing and the command that makes it. It asks only what the store's own user
/// may: the collections it may see, by the lines' name, and a find hinted at the index by its name.
/// </summary>
internal static class AuditIndexes
{
    /// <summary>The name the server gives the index on the writer and the line's place.</summary>
    public const string WriterIndex = "writer_1__id_1";

    /// <summary>The code the server refuses a find with when its hint names no index.</summary>
    private const int BadValue = 2;

    /// <summary>
    /// Refuses a database whose lines the setup didn't make, or whose writer index is missing, naming it and the
    /// setup's command; any other refusal of the find is the server's own, and goes on as it is.
    /// </summary>
    public static async Task CheckAsync(IMongoDatabase database, string where)
    {
        var command = new SetupCommandHoles(database.DatabaseNamespace.DatabaseName, AuditFormat.Folder);
        string setup = MessageText.Format(MongoAuditErrorMessage.SetupCommand, command);
        if ((await ListTheLinesAsync(database)).Count == 0)
        {
            var missing = new LinesMissingHoles(where, AuditLineDocument.Collection, setup);
            throw new InvalidOperationException(MessageText.Format(MongoAuditErrorMessage.LinesMissing, missing));
        }

        try
        {
            await FindThroughTheWriterIndexAsync(database.GetCollection<BsonDocument>(AuditLineDocument.Collection));
        }
        catch (MongoCommandException refused) when (refused.Code == BadValue)
        {
            var missing = new WriterIndexMissingHoles(where, WriterIndex, setup);
            throw new InvalidOperationException(MessageText.Format(MongoAuditErrorMessage.WriterIndexMissing, missing),
                refused);
        }
    }

    /// <summary>At most one line, found through the writer index named by its name.</summary>
    public static Task<List<BsonDocument>> FindThroughTheWriterIndexAsync(IMongoCollection<BsonDocument> lines) =>
        lines.Find(FilterDefinition<BsonDocument>.Empty, new FindOptions { Hint = WriterIndex }).Limit(1)
            .ToListAsync();

    /// <summary>
    /// The lines' collection's name if the database holds it and the caller may see it, else nothing; the driver asks
    /// for names only.
    /// </summary>
    public static async Task<List<string>> ListTheLinesAsync(IMongoDatabase database)
    {
        var options = new ListCollectionNamesOptions
        {
            Filter = new BsonDocument("name", AuditLineDocument.Collection),
            AuthorizedCollections = true
        };
        return await (await database.ListCollectionNamesAsync(options)).ToListAsync();
    }
}
