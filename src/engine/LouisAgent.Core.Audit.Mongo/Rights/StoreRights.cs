using LouisAgent.Abstractions.Logging;
using LouisAgent.Core.Audit.Mongo.Lines;
using LouisAgent.Core.Audit.Mongo.Messages;
using LouisAgent.Core.Audit.Mongo.Messages.Holes.Rights;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace LouisAgent.Core.Audit.Mongo.Rights;

/// <summary>
/// What the store's start says of the rights its address's user holds: every action beyond finding and inserting lines
/// that reaches the lines, or that the rights couldn't be read. It never refuses, and never names the user.
/// </summary>
internal static class StoreRights
{
    /// <summary>The actions the store itself takes on its lines.</summary>
    private static readonly string[] TheStoresActions = ["find", "insert"];

    private static readonly ILogger Log = AgentLogging.LoggerFactory.CreateLogger(typeof(StoreRights));

    /// <summary>Logs the actions beyond the store's that reach its lines, or that they couldn't be read; none, nothing.</summary>
    public static async Task SayAsync(IMongoDatabase database, string where)
    {
        IReadOnlyList<string>? beyond = await ReadBeyondAsync(database);
        if (beyond is null)
        {
            Log.Log(LogLevel.Warning, MongoAuditLogMessage.RightsUnread, new RightsUnreadHoles(where));
            return;
        }

        if (beyond.Count == 0) return;
        var named = new RightsBeyondTheStoreHoles(where, string.Join(", ", beyond));
        Log.Log(LogLevel.Warning, MongoAuditLogMessage.RightsBeyondTheStore, named);
    }

    /// <summary>
    /// The actions beyond the store's that reach its lines, in order, from the server's own list of the user's
    /// privileges; none when the server doesn't give that list.
    /// </summary>
    private static async Task<IReadOnlyList<string>?> ReadBeyondAsync(IMongoDatabase database)
    {
        var ask = new BsonDocument { { "connectionStatus", 1 }, { "showPrivileges", true } };
        try
        {
            BsonDocument reply = await database.RunCommandAsync<BsonDocument>(ask);
            if (reply.GetValue("authInfo", BsonNull.Value) is not BsonDocument auth) return null;
            if (auth.GetValue("authenticatedUserPrivileges", BsonNull.Value) is not BsonArray granted) return null;

            string name = database.DatabaseNamespace.DatabaseName;
            return
            [
                .. granted.Select(privilege => BsonSerializer.Deserialize<GrantedPrivilege>(privilege.AsBsonDocument))
                    .Where(privilege => privilege.Reaches(name, AuditLineDocument.Collection))
                    .SelectMany(privilege => privilege.Actions).Except(TheStoresActions).Distinct()
                    .Order(StringComparer.Ordinal)
            ];
        }
        catch (Exception)
        {
            // Reading the rights only informs the start, so any failure to read them is said, never a refusal.
            return null;
        }
    }
}
