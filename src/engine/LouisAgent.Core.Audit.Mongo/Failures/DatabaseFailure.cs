using MongoDB.Driver;

namespace LouisAgent.Core.Audit.Mongo.Failures;

/// <summary>
/// What an error says of a call to the database: whether it is the database, or the way to it, that failed, and
/// whether the call only ran out of time.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
internal static class DatabaseFailure
{
    /// <summary>Whether the error is the driver's word that the database, or the way to it, failed.</summary>
    public static bool ComesFromTheDatabase(Exception failure) => failure is MongoException or TimeoutException;

    /// <summary>Whether the call got no answer in time, rather than being refused or cut off.</summary>
    public static bool RanOutOfTime(Exception failure) =>
        failure is TimeoutException or MongoConnectionException { ContainsTimeoutException: true };
}
