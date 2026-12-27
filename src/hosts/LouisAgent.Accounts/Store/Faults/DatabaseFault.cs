using System.Data.Common;
using System.Runtime.ExceptionServices;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LouisAgent.Accounts.Store.Faults;

/// <summary>
/// Tells an error of the database from everything else that can go wrong, so its trouble is never told to a person as
/// a mistake of theirs.
/// </summary>
internal static class DatabaseFault
{
    /// <summary>SQL Server's two numbers for a row whose key is there already.</summary>
    private const int DuplicateIndexKey = 2601, DuplicateKey = 2627;

    /// <summary>Its number for a text longer than its column, and the one an older database gives.</summary>
    private const int TextTooLong = 2628, TextTooLongBefore = 8152;

    /// <summary>Its number for a row that names another one that isn't there.</summary>
    private const int NamedRowMissing = 547;

    /// <summary>The SQL client's name, which an error it throws itself carries as its source.</summary>
    private static readonly string Client = typeof(SqlConnection).Assembly.GetName().Name!;

    /// <summary>Whether the save was refused because somebody else's was first with the same key.</summary>
    public static bool IsDuplicate(DbUpdateException error) =>
        error.InnerException is SqlException { Number: DuplicateIndexKey or DuplicateKey };

    /// <summary>Whether the save was refused because a text in it is longer than its column.</summary>
    public static bool IsTooLong(DbUpdateException error) =>
        error.InnerException is SqlException { Number: TextTooLong or TextTooLongBefore };

    /// <summary>Whether the save was refused because what it belongs to is gone, such as a deleted account.</summary>
    public static bool IsOwnerGone(DbUpdateException error) =>
        error.InnerException is SqlException { Number: NamedRowMissing };

    /// <summary>
    /// Throws the database's own error when it is what this one came from: Identity hands on every error of a
    /// passkey's check as a passkey that failed.
    /// </summary>
    public static void ThrowIfBehind(Exception? error)
    {
        for (var cause = error; cause is not null; cause = cause.InnerException)
        {
            // No connection left to give is the client's own error, of a type anything could throw.
            if (cause is DbException || cause.Source == Client) ExceptionDispatchInfo.Throw(cause);
        }
    }
}
