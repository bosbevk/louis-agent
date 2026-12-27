using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.Store;
using LouisAgent.Accounts.Migrations;
using LouisAgent.Accounts.Users;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LouisAgent.Accounts.Store;

/// <summary>
/// Brings the accounts database up to date when the host starts: the migrations it hasn't had yet, and a row for each
/// tenant the products name, which a new account's membership points at.
/// </summary>
public static class AccountsMigrator
{
    /// <summary>
    /// Applies what's missing and makes sure these tenants exist; says what it did in the log. When two accounts share
    /// an email or a user name it changes nothing and throws, naming them by their ids.
    /// </summary>
    public static async Task MigrateAsync(AccountsDbContext db, IReadOnlyCollection<string> tenants, ILogger log,
        CancellationToken cancellationToken = default)
    {
        var pending = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
        try
        {
            await db.Database.MigrateAsync(cancellationToken);
        }
        catch (SqlException e) when (e.Number == OneAccountManyTenants.AccountsDoubled)
        {
            var doubled = await FindDoubledAsync(db, cancellationToken);
            log.Log(LogLevel.Critical, AccountLogMessage.AccountsDoubled, doubled, tag: "ACCOUNTS");
            throw new InvalidOperationException(MessageText.Format(AccountErrorMessage.AccountsDoubled, doubled), e);
        }

        await AddMissingAsync(db, tenants, cancellationToken);
        var migrated = new MigratedHoles(pending.Count);
        log.Log(LogLevel.Information, AccountLogMessage.Migrated, migrated, tag: "ACCOUNTS");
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

    /// <summary>Makes the row of each of these tenants that has none, named by its id until somebody renames it.</summary>
    private static async Task AddMissingAsync(AccountsDbContext db, IReadOnlyCollection<string> tenants,
        CancellationToken cancellationToken)
    {
        var there = await db.Tenants.Where(t => tenants.Contains(t.Id)).Select(t => t.Id)
            .ToListAsync(cancellationToken);
        var missing = tenants.Except(there).Select(id => new Tenant
        {
            Id = id,
            Name = id
        });
        db.Tenants.AddRange(missing);
        await db.SaveChangesAsync(cancellationToken);
    }
}
