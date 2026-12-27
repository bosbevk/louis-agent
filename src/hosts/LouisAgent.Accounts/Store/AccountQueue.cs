using Microsoft.EntityFrameworkCore;

namespace LouisAgent.Accounts.Store;

/// <summary>
/// Lets one request at a time work on an account, across every instance of the host. The work is one transaction: all
/// of what it saves is kept, or none.
/// </summary>
/// <remarks>
/// Pessimistic locking, on the account's row: the database is the one place every instance shares, so the line forms
/// there, and the work sees the account as the request before it left it.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/ef/core/miscellaneous/connection-resiliency">Execution strategies and transactions</seealso>
internal static class AccountQueue
{
    /// <summary>
    /// Waits for the account's turn, then does the work. The work reads the account itself, and may run again when
    /// the connection drops.
    /// </summary>
    public static Task<T> RunAsync<T>(AccountsDbContext db, string userId, Func<Task<T>> work) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            // What was read before the turn came, or by a try that failed, may be old.
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync();

            // The update lock is held until the transaction ends, and the row it reads is the one the work gets.
            await db.Users.FromSql($"SELECT * FROM AspNetUsers WITH (UPDLOCK, ROWLOCK) WHERE Id = {userId}")
                .LoadAsync();

            var result = await work();
            await transaction.CommitAsync();
            return result;
        });
}
