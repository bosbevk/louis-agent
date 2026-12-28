using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.Store;
using LouisAgent.Accounts.Migrations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LouisAgent.Accounts.Store;

/// <summary>
/// Brings the accounts database up to date when the host starts, with the migrations it hasn't had yet. One that holds
/// accounts waits for a person's word that a copy was taken.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public static class AccountsMigrator
{
    /// <summary>
    /// Applies what's missing and says so in the log. It changes nothing and throws when the word
    /// (<paramref name="copyTakenBefore"/>) is needed and doesn't name this upgrade, or when two accounts share an
    /// email or a user name.
    /// </summary>
    public static async Task MigrateAsync(AccountsDbContext db, string? copyTakenBefore, ILogger log,
        CancellationToken cancellationToken = default)
    {
        var applied = (await db.Database.GetAppliedMigrationsAsync(cancellationToken)).ToList();
        var waiting = db.Database.GetMigrations().Except(applied).ToList();

        // A database that never had a migration has no tables, so nobody has an account in it.
        bool isAsked = applied.Count > 0 && waiting.Count > 0;
        bool isCopyTaken = isAsked && waiting[^1] == copyTakenBefore;
        if (isAsked && !isCopyTaken)
        {
            // A count reads no column, so it works on the tables of any earlier version.
            int accounts = await db.Users.CountAsync(cancellationToken);
            if (accounts > 0) throw CopyNeeded(accounts, waiting[^1]);
        }

        try
        {
            await ApplyAsync(db, isCopyTaken, cancellationToken);
        }
        catch (SqlException e) when (e.Number == OneAccountManyTenants.CopyNeeded && !isCopyTaken)
        {
            // Somebody registered with the earlier version after the count above.
            throw CopyNeeded(await db.Users.CountAsync(cancellationToken), waiting[^1], e);
        }
        catch (SqlException e) when (e.Number == OneAccountManyTenants.AccountsDoubled)
        {
            var doubled = await FindDoubledAsync(db, cancellationToken);
            log.Log(LogLevel.Critical, AccountLogMessage.AccountsDoubled, doubled, tag: "ACCOUNTS");
            throw new InvalidOperationException(MessageText.Format(AccountErrorMessage.AccountsDoubled, doubled), e);
        }

        var migrated = new MigratedHoles(waiting.Count);
        log.Log(LogLevel.Information, AccountLogMessage.Migrated, migrated, tag: "ACCOUNTS");
    }

    /// <summary>
    /// Applies the migrations, on a connection that carries the person's word when there is one: the migration that
    /// moves people looks for it once nobody can register any more.
    /// </summary>
    private static async Task ApplyAsync(AccountsDbContext db, bool isCopyTaken, CancellationToken cancellationToken)
    {
        if (!isCopyTaken)
        {
            await db.Database.MigrateAsync(cancellationToken);
            return;
        }

        // The value lives as long as the connection is open, so it is held open around the migrations.
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await db.Database.ExecuteSqlAsync(
                $"EXEC sp_set_session_context {OneAccountManyTenants.CopyTaken}, 1", cancellationToken);
            await db.Database.MigrateAsync(cancellationToken);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    /// <summary>The refusal of an upgrade with no word: how many accounts there are, and what to do.</summary>
    private static InvalidOperationException CopyNeeded(int accounts, string upgrade, Exception? told = null)
    {
        var needed = new CopyNeededHoles(accounts, upgrade);
        return new InvalidOperationException(MessageText.Format(AccountErrorMessage.CopyNeeded, needed), told);
    }

    /// <summary>The accounts that share an email or a user name with another, by id, those with one email together.</summary>
    private static async Task<AccountsDoubledHoles> FindDoubledAsync(AccountsDbContext db,
        CancellationToken cancellationToken)
    {
        // Only the columns both versions of the table have.
        var ids = await db.Users.Where(user => db.Users.Any(other => other.Id != user.Id &&
                ((user.NormalizedEmail != null && other.NormalizedEmail == user.NormalizedEmail) ||
                 (user.NormalizedUserName != null && other.NormalizedUserName == user.NormalizedUserName))))
            .OrderBy(user => user.NormalizedEmail).ThenBy(user => user.Id)
            .Select(user => user.Id)
            .ToListAsync(cancellationToken);
        return new AccountsDoubledHoles(ids.Count, string.Join(", ", ids));
    }
}
