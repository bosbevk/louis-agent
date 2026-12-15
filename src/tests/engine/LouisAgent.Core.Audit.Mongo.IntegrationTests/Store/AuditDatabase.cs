using MongoDB.Bson;
using MongoDB.Driver;
using static LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof.AuditCollections;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Store;

/// <summary>
/// A database of one test's own on the server a setting names, empty or set up as the person's setup makes it, and
/// dropped again after the test. Where the setting names no server the test is skipped, and fails under
/// <c>INTEGRATION_REQUIRED</c>.
/// </summary>
internal sealed class AuditDatabase
{
    /// <summary>The database users sign in to when the server's address names none.</summary>
    private const string Admin = "admin";

    /// <summary>Holds the admin's client and the address that names this database.</summary>
    private AuditDatabase(MongoClient client, MongoUrl url)
    {
        Client = client;
        Url = url;
        Database = client.GetDatabase(url.DatabaseName);
    }

    /// <summary>The admin's client on the server.</summary>
    public MongoClient Client { get; }

    /// <summary>The server's address as the admin, naming this database.</summary>
    public MongoUrl Url { get; }

    /// <summary>The test's database, as the admin sees it.</summary>
    public IMongoDatabase Database { get; }

    /// <summary>The store's settings, at this database as the admin.</summary>
    public MongoAuditOptions Options => new() { Url = Url.ToString() };

    /// <summary>The lines' collection, as the admin reads it.</summary>
    public IMongoCollection<BsonDocument> Lines => Database.GetCollection<BsonDocument>(LinesCollection);

    /// <summary>The writers' collection, as the admin reads and writes it.</summary>
    public IMongoCollection<BsonDocument> Writers => Database.GetCollection<BsonDocument>(WritersCollection);

    /// <summary>A database of the test's own with nothing in it.</summary>
    public static AuditDatabase MakeEmpty(string setting)
    {
        string? server = Environment.GetEnvironmentVariable(setting);
        Outside.Tool(!string.IsNullOrEmpty(server), $"{setting} isn't set: the audit store isn't run on it here");
        MongoUrl url = MongoUrl.Create(server);
        MongoUrlBuilder named = new(server)
        {
            DatabaseName = $"audit_store_{Guid.NewGuid():N}",
            AuthenticationSource = url.AuthenticationSource ?? url.DatabaseName ?? Admin
        };
        return new AuditDatabase(new MongoClient(url), named.ToMongoUrl());
    }

    /// <summary>
    /// A database of the test's own, its two collections and the writer index made as the setup makes them.
    /// </summary>
    public static async Task<AuditDatabase> SetUpAsync(string setting)
    {
        AuditDatabase made = MakeEmpty(setting);
        await LinesWithWriterIndexAsync(made.Database);
        await made.Database.CreateCollectionAsync(WritersCollection);
        return made;
    }

    /// <summary>Every line the database holds, in their places' order, as the admin reads them.</summary>
    public Task<List<BsonDocument>> ReadLinesAsync() =>
        Lines.Find(Filter.Empty).Sort(Sort.Ascending("_id")).ToListAsync();

    /// <summary>Drops the test's database, and lets the client go.</summary>
    public async Task DropAsync()
    {
        await Client.DropDatabaseAsync(Url.DatabaseName);
        Client.Dispose();
    }
}
