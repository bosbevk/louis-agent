using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Mongo.Messages;
using LouisAgent.Core.Audit.Mongo.Messages.Holes;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LouisAgent.Core.Audit.Mongo.Lines;

/// <summary>
/// The store's start check: the lines' and the writers' collections and the writer index are there, made by the
/// person's setup, or the store won't start, naming what is missing and the command that makes it. It asks only what
/// the store's own user may: the collections it may see, by their names, and a find hinted at the index by its name.
/// </summary>
internal static class AuditIndexes
{
    /// <summary>The name the server gives the index on the writer and the line's place.</summary>
    public const string WriterIndex = "writer_1__id_1";

    /// <summary>The code the server refuses a find with when its hint names no index.</summary>
    private const int BadValue = 2;

    /// <summary>
    /// Refuses a database where the setup didn't make the lines' collection or the writers' one, named by the store,
    /// or whose writer index is missing, naming it and the setup's command; any other refusal of the find is the
    /// server's own, and goes on as it is.
    /// </summary>
    public static async Task CheckAsync(IMongoDatabase database, string where, string writers)
    {
        var command = new SetupCommandHoles(database.DatabaseNamespace.DatabaseName, AuditFormat.Folder);
        string setup = MessageText.Format(MongoAuditErrorMessage.SetupCommand, command);
        string[] collections = [AuditLineDocument.Collection, writers];
        List<string> listed = await ListTheCollectionsAsync(database, collections);
        string[] absent = [.. collections.Where(collection => !listed.Contains(collection))];
        if (absent.Length > 0)
        {
            var missing = new LinesMissingHoles(where, string.Join(" or ", absent), setup);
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
    /// The names among these the database holds as collections the caller may see; the driver asks for names only.
    /// </summary>
    public static async Task<List<string>> ListTheCollectionsAsync(IMongoDatabase database, string[] names)
    {
        var options = new ListCollectionNamesOptions
        {
            Filter = new BsonDocument("name", new BsonDocument("$in", new BsonArray(names))),
            AuthorizedCollections = true
        };
        return await (await database.ListCollectionNamesAsync(options)).ToListAsync();
    }
}
