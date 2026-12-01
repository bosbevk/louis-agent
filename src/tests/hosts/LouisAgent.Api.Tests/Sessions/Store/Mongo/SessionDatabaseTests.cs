using LouisAgent.Api.Config;
using LouisAgent.Api.Sessions.Store.Mongo;
using MongoDB.Driver;

namespace LouisAgent.Api.Tests.Sessions.Store.Mongo;

/// <summary>
/// The chats' database owns the client it opened, so when the host's container lets it go, the client goes with it;
/// the memory store has none to let go.
/// </summary>
public class SessionDatabaseTests
{
    /// <summary>A Mongo store's settings, at an address nothing needs to answer.</summary>
    private static readonly SessionStoreOptions Mongo = new()
    {
        Store = SessionStoreKind.Mongo,
        Url = "mongodb://127.0.0.1:1/chats"
    };

    /// <summary>Once the database is let go, its client refuses work, and its name was the address's.</summary>
    [Test]
    public void LettingTheDatabaseGo_LetsItsClientGo()
    {
        var sessions = SessionDatabase.For(Mongo);
        var database = sessions.Database!;

        sessions.Dispose();

        Assert.Multiple(() =>
        {
            Assert.That(database.DatabaseNamespace.DatabaseName, Is.EqualTo("chats"));
            Assert.That(() => database.Client.ListDatabaseNames(), Throws.TypeOf<ObjectDisposedException>());
        });
    }

    /// <summary>The memory store has no database, and letting it go is nothing.</summary>
    [Test]
    public void TheMemoryStore_HasNoDatabase_AndGoesQuietly()
    {
        var sessions = SessionDatabase.For(new SessionStoreOptions());

        Assert.Multiple(() =>
        {
            Assert.That(sessions.Database, Is.Null);
            Assert.That(sessions.Dispose, Throws.Nothing);
        });
    }
}
