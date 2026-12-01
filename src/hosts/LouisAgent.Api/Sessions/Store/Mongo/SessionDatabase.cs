using LouisAgent.Api.Config;
using MongoDB.Driver;

namespace LouisAgent.Api.Sessions.Store.Mongo;

/// <summary>
/// The MongoDB the chats are kept in, or none when the host keeps them in memory: what the sessions and any library
/// keeping its own data beside them, as the budgets do, ask to choose their store. It owns the client it opened.
/// </summary>
/// <remarks>
/// Memory is a choice the settings make, so none is said plainly rather than by a service the container lacks, and a
/// Mongo store whose settings can't be read stops the host instead of falling back to memory. One for the process, so
/// the store never changes while it runs, and the container lets its client go when the host stops.
/// </remarks>
public sealed class SessionDatabase : IDisposable
{
    /// <summary>The database a store's address names when it names none.</summary>
    private const string DefaultName = "louis_agent";

    /// <summary>The client this database was opened on; none for the memory store.</summary>
    private readonly MongoClient? _client;

    /// <summary>The database on the client, named by the address or the default; none without a client.</summary>
    private SessionDatabase(MongoClient? client, string name)
    {
        _client = client;
        Database = client?.GetDatabase(name);
    }

    /// <summary>The database the settings name; none for the memory store.</summary>
    public IMongoDatabase? Database { get; }

    /// <summary>
    /// The database the settings name: the one the address names, or <see cref="DefaultName"/>; none for memory.
    /// </summary>
    public static SessionDatabase For(SessionStoreOptions options)
    {
        if (options.Store != SessionStoreKind.Mongo) return new SessionDatabase(null, DefaultName);

        var address = MongoUrl.Create(options.Url);
        return new SessionDatabase(new MongoClient(address), address.DatabaseName ?? DefaultName);
    }

    /// <summary>Lets the database's client go, and with it its connections.</summary>
    public void Dispose() => _client?.Dispose();
}
