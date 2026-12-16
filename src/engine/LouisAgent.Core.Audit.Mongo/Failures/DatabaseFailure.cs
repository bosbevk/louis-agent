using MongoDB.Driver;

namespace LouisAgent.Core.Audit.Mongo.Failures;

/// <summary>What an error says of a call to the database.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
internal static class DatabaseFailure
{
    /// <summary>Whether the error is the driver's word that the database, or the way to it, failed.</summary>
    public static bool ComesFromTheDatabase(Exception failure) => failure is MongoException or TimeoutException;

    /// <summary>What failed, on one line: the kind of error and the first line of what the driver says.</summary>
    public static string Describe(Exception failure)
    {
        // The driver puts its whole view of the servers into some messages, stack traces and all.
        string firstLine = failure.Message.Split('\n')[0].TrimEnd('\r');
        return $"{failure.GetType().Name}: {firstLine}";
    }
}
