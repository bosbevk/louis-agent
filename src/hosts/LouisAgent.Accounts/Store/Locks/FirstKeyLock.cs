using System.Data;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.Store.Locks;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace LouisAgent.Accounts.Store.Locks;

/// <summary>
/// Lets one copy of the host at a time make the key every sign-in is sealed with, across every copy on one accounts
/// database. The turn goes with the copy's connection, so one that dies keeps nobody out.
/// </summary>
/// <remarks>
/// Pessimistic locking, by a named lock of SQL Server's, as EF Core takes one around the migrations: the database is
/// what every copy surely shares, while a lock on a file is left out without a word on a share that has none.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/sql/relational-databases/system-stored-procedures/sp-getapplock-transact-sql">sp_getapplock</seealso>
internal static class FirstKeyLock
{
    /// <summary>The lock's name, which the server's own list of locks shows.</summary>
    private const string Name = "LouisAgent.FirstSignInKey";

    /// <summary>
    /// How long a copy waits for its turn. A key is made in well under a second, and SQL Server takes about half a
    /// minute to notice that a whole machine is gone, so a longer wait would only hide that something is wrong.
    /// </summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(1);

    /// <summary>What the command itself gets on top of the wait, so the lock's own answer always comes first.</summary>
    private static readonly TimeSpan ForTheAnswer = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Waits for this copy's turn, then does the work. A turn that doesn't come stops the start, with the reason in
    /// the log; the work may run again when the connection drops.
    /// </summary>
    public static void Hold(WebApplication app, Action work, TimeSpan? patience = null)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountsDbContext>();
        MakeDatabaseIfMissing(db);

        var wait = patience ?? Patience;
        db.Database.SetCommandTimeout(wait + ForTheAnswer);
        bool hadItsTurn = db.Database.CreateExecutionStrategy().Execute(() =>
        {
            // The lock belongs to the transaction, so it ends with it, or with the connection.
            using var transaction = db.Database.BeginTransaction();
            if (!TryTake(db, wait)) return false;

            work();
            return true;
        });
        if (hadItsTurn) return;

        var over = new FirstSignInKeyWaitHoles(wait, Name);
        app.Logger.Log(LogLevel.Critical, AccountLogMessage.FirstSignInKeyWaitOver, over, tag: "ACCOUNTS");
        throw new InvalidOperationException(MessageText.Format(AccountErrorMessage.FirstSignInKeyWaitOver, over));
    }

    /// <summary>Asks for the lock, and gives back whether it came in time.</summary>
    private static bool TryTake(AccountsDbContext db, TimeSpan wait)
    {
        var answer = new SqlParameter("@answer", SqlDbType.Int) { Direction = ParameterDirection.Output };
        db.Database.ExecuteSql($"""
                                EXEC {answer} = sp_getapplock @Resource = {Name}, @LockMode = 'Exclusive',
                                    @LockTimeout = {(int)wait.TotalMilliseconds}
                                """);
        // Zero is at once and one is after a wait; every refusal is below zero.
        return (int)answer.Value >= 0;
    }

    /// <summary>
    /// Makes the database when it isn't there, as at a product's very first start: the lock is kept in it. Its tables
    /// are the migrations' work.
    /// </summary>
    private static void MakeDatabaseIfMissing(AccountsDbContext db)
    {
        var database = db.GetService<IRelationalDatabaseCreator>();
        // A copy that finds another making it stops on the database's own error, with no key made. Going on would open
        // the database before the other has set it up, which stops the other halfway.
        if (!database.Exists()) database.Create();
    }
}
