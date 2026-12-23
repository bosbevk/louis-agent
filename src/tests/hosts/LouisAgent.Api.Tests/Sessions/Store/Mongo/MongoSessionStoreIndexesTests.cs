using LouisAgent.Api.Sessions.Store.Mongo;

namespace LouisAgent.Api.Tests.Sessions.Store.Mongo;

/// <summary>
/// The session store makes its indexes before its first call, and a database that was away then doesn't spoil the
/// calls after it.
/// </summary>
public class MongoSessionStoreIndexesTests
{
    /// <summary>
    /// The indexes the store needs: how long each collection keeps a chat, and the order of its turns.
    /// </summary>
    private const int IndexesNeeded = 3;

    /// <summary>The database is away at the first call and back at the next, which works, its indexes made.</summary>
    [Test]
    public async Task ADatabaseAwayAtTheFirstCall_IsUsedOnceItIsBack()
    {
        var server = new MongoStandIn.Server();
        var store = new MongoSessionStore(server.Open(), TimeSpan.FromDays(30));
        await Assert.ThatAsync(() => store.DeleteAsync("chat"), Throws.InstanceOf<TimeoutException>(),
            "the database is away");

        server.Answers = true;
        int askedWhileAway = server.IndexesAsked;

        await Assert.ThatAsync(() => store.DeleteAsync("chat"), Throws.Nothing, "the database is back");
        Assert.That(server.IndexesAsked - askedWhileAway, Is.EqualTo(IndexesNeeded));
    }

    /// <summary>Once the indexes are there, no later call asks for them again.</summary>
    [Test]
    public async Task TheIndexes_AreMadeOnce()
    {
        var server = new MongoStandIn.Server { Answers = true };
        var store = new MongoSessionStore(server.Open(), TimeSpan.FromDays(30));

        await store.DeleteAsync("chat");
        await store.DeleteAsync("another chat");

        Assert.That(server.IndexesAsked, Is.EqualTo(IndexesNeeded));
    }
}
