using MongoDB.Bson;
using MongoDB.Driver;
using static LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof.AuditCollections;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof;

/// <summary>
/// A user of one test's own on MongoDB, made in <c>admin</c> with a role of its own over one database's collections,
/// as the person's setup makes the store's; dropped again after the test.
/// </summary>
internal sealed class StoreUser
{
    /// <summary>Where users and roles live.</summary>
    private const string Admin = "admin";

    private readonly IMongoDatabase _admin;
    private readonly string _role;
    private readonly string _name;

    /// <summary>Holds the user's names and the address that signs in as it.</summary>
    private StoreUser(IMongoDatabase admin, string role, string name, MongoUrl url)
    {
        _admin = admin;
        _role = role;
        _name = name;
        Url = url;
    }

    /// <summary>The server's address signing in as this user, naming the test's database.</summary>
    public MongoUrl Url { get; }

    /// <summary>The store's own privileges: lines found and inserted, writers found, inserted and updated.</summary>
    public static BsonArray TheStoresPrivileges(string database) =>
    [
        Privilege(database, LinesCollection, "find", "insert"),
        Privilege(database, WritersCollection, "find", "insert", "update")
    ];

    /// <summary>A role's privilege: these actions on one collection of one database.</summary>
    public static BsonDocument Privilege(string database, string collection, params string[] actions) =>
        new()
        {
            { "resource", new BsonDocument { { "db", database }, { "collection", collection } } },
            { "actions", new BsonArray(actions) }
        };

    /// <summary>
    /// Makes a role with these privileges and a user holding it alone, both under names of their own, as the admin
    /// the client signs in as.
    /// </summary>
    public static async Task<StoreUser> MakeAsync(MongoClient client, MongoUrl server, string database,
        BsonArray privileges)
    {
        IMongoDatabase admin = client.GetDatabase(Admin);
        string role = $"audit_writer_{Guid.NewGuid():N}";
        await admin.RunCommandAsync<BsonDocument>(new BsonDocument
            { { "createRole", role }, { "privileges", privileges }, { "roles", new BsonArray() } });

        string password = Guid.NewGuid().ToString("N");
        string name = $"audit_store_{Guid.NewGuid():N}";
        var roles = new BsonArray { new BsonDocument { { "role", role }, { "db", Admin } } };
        await admin.RunCommandAsync<BsonDocument>(new BsonDocument
            { { "createUser", name }, { "pwd", password }, { "roles", roles } });

        MongoUrlBuilder asUser = new(server.ToString())
        {
            Username = name,
            Password = password,
            AuthenticationSource = Admin,
            DatabaseName = database
        };
        return new StoreUser(admin, role, name, asUser.ToMongoUrl());
    }

    /// <summary>Drops the user, then its role.</summary>
    public async Task DropAsync()
    {
        await _admin.RunCommandAsync<BsonDocument>(new BsonDocument("dropUser", _name));
        await _admin.RunCommandAsync<BsonDocument>(new BsonDocument("dropRole", _role));
    }
}
