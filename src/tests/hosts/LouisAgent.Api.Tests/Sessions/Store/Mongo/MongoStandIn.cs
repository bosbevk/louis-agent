using System.Reflection;
using MongoDB.Driver;

namespace LouisAgent.Api.Tests.Sessions.Store.Mongo;

/// <summary>
/// A MongoDB for a test of when the store makes its indexes: it can be away and come back, counts the indexes it was
/// asked for, and knows only the calls a chat's delete makes.
/// </summary>
/// <remarks>
/// Proxy (Gang of Four), made by .NET's own <see cref="DispatchProxy"/>: the driver's interfaces have well over a
/// hundred members and the test needs five, so any other call is refused by name rather than answered with a guess.
/// </remarks>
internal class MongoStandIn : DispatchProxy
{
    /// <summary>What the database, its collections and their indexes share.</summary>
    private Server _server = null!;

    /// <summary>The server behind the stand-in: whether it answers, and how many indexes it was asked for.</summary>
    internal sealed class Server
    {
        private int _indexesAsked;

        /// <summary>Whether the server can be reached.</summary>
        public bool Answers { get; set; }

        /// <summary>How many indexes it was asked to make, answered or not.</summary>
        public int IndexesAsked => _indexesAsked;

        /// <summary>The database a store is given, on this server.</summary>
        public IMongoDatabase Open() => (IMongoDatabase)StandIn(typeof(IMongoDatabase), this);

        /// <summary>Makes an index, or fails as the driver does when it finds no server in time.</summary>
        public async Task<string> MakeIndexAsync()
        {
            Interlocked.Increment(ref _indexesAsked);
            await Task.Yield();
            return Answers ? "index" : throw new TimeoutException("No server answered.");
        }
    }

    /// <inheritdoc/>
    protected override object? Invoke(MethodInfo? method, object?[]? args) => method!.Name switch
    {
        nameof(IMongoDatabase.GetCollection) => StandIn(method.ReturnType, _server),
        $"get_{nameof(IMongoCollection<object>.Indexes)}" => StandIn(method.ReturnType, _server),
        nameof(IMongoIndexManager<object>.CreateOneAsync) => _server.MakeIndexAsync(),
        nameof(IMongoCollection<object>.DeleteOneAsync) or nameof(IMongoCollection<object>.DeleteManyAsync) =>
            Task.FromResult<DeleteResult>(new DeleteResult.Acknowledged(1)),
        _ => throw new NotSupportedException(method.Name)
    };

    /// <summary>One of the driver's interfaces, answered by this server.</summary>
    private static object StandIn(Type driversInterface, Server server)
    {
        object standIn = Create(driversInterface, typeof(MongoStandIn));
        ((MongoStandIn)standIn)._server = server;
        return standIn;
    }
}
