using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.Operators;
using LouisAgent.Accounts.Store;
using LouisAgent.Accounts.Tenants;
using LouisAgent.Choices;
using Microsoft.EntityFrameworkCore;

namespace LouisAgent.Accounts.Operators;

/// <summary>
/// The people the settings name as operators, as owners in the tenant of every product for the operator. The start
/// only adds: a row that is there stays as it is, and gives nobody the operator's rights.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
internal static class OperatorMemberships
{
    /// <summary>
    /// Adds each membership that is missing, and tells of each id that no account has, which makes nothing.
    /// </summary>
    public static async Task AddMissingAsync(AccountsDbContext db, AccountsOptions options, ProductHosts products,
        ILogger log, CancellationToken cancellationToken = default)
    {
        string[] ids = [.. options.OperatorIds];
        var accounts = await db.Users.Where(user => ids.Contains(user.Id)).Select(user => user.Id)
            .ToListAsync(cancellationToken);
        LogWithoutAccount(options, accounts, log);

        foreach (string tenant in TenantsOf(products))
            foreach (string account in accounts)
                await AddAsync(db, new Membership(account, tenant) { Role = MembershipRole.Owner }, cancellationToken);
    }

    /// <summary>
    /// Warns, in one line, when nobody can be the operator here: no product is for one, or the settings name nobody.
    /// </summary>
    public static void LogNoDoor(AccountsOptions options, ProductHosts products, ILogger log)
    {
        var door = new NoOperatorsDoorHoles(TenantsOf(products).Count(), options.OperatorIds.Count);
        if (door.Products == 0 || door.People == 0)
            log.Log(LogLevel.Warning, AccountLogMessage.NoOperatorsDoor, door, tag: "ACCOUNTS");
    }

    /// <summary>
    /// Warns, in one line that names nobody, how many operators have no second step, and what to do; it stops nothing.
    /// </summary>
    public static async Task LogWithoutSecondStepAsync(AccountsDbContext db, AccountsOptions options,
        bool countsPasskeys, ILogger log, CancellationToken cancellationToken = default)
    {
        string[] ids = [.. options.OperatorIds];
        int count = await db.Users.CountAsync(user => ids.Contains(user.Id) && !user.TwoFactorEnabled &&
            !(countsPasskeys && db.UserPasskeys.Any(passkey => passkey.UserId == user.Id)), cancellationToken);
        if (count == 0) return;

        var without = new OperatorsWithoutSecondStepHoles(count);
        log.Log(LogLevel.Warning, AccountLogMessage.OperatorsWithoutSecondStep, without, tag: "ACCOUNTS");
    }

    /// <summary>The tenant of each product for the operator.</summary>
    private static IEnumerable<string> TenantsOf(ProductHosts products) => products.Products.Values
        .Where(product => product.Audience == ProductAudience.Operator).Select(product => product.Tenant)
        .OfType<string>();

    /// <summary>
    /// Warns of each entry that is no account's id, by its place: somebody may have typed an address there, which the
    /// log keeps out.
    /// </summary>
    private static void LogWithoutAccount(AccountsOptions options, IReadOnlyList<string> accounts, ILogger log)
    {
        foreach (var (entry, id) in options.Operators.Index())
        {
            if (id.Length == 0 || accounts.Contains(id, StringComparer.OrdinalIgnoreCase)) continue;
            var missing = new OperatorWithoutAccountHoles(entry);
            log.Log(LogLevel.Warning, AccountLogMessage.OperatorWithoutAccount, missing, tag: "ACCOUNTS");
        }
    }

    /// <summary>Adds the person's row in the tenant, when there is none and their account is still there.</summary>
    private static Task AddAsync(AccountsDbContext db, Membership owner, CancellationToken cancellationToken)
    {
        string role = owner.Role.Wire();

        // One statement that holds the account and the row's place until it is done. So of two hosts that start
        // together the second waits and then finds the row, and an account deleted meanwhile gets none.
        return db.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO [Memberships] ([AccountId], [TenantId], [Role])
             SELECT [Id], {owner.TenantId}, {role}
             FROM [AspNetUsers] WITH (HOLDLOCK)
             WHERE [Id] = {owner.AccountId} AND NOT EXISTS (SELECT 1 FROM [Memberships] WITH (UPDLOCK, HOLDLOCK)
                 WHERE [AccountId] = {owner.AccountId} AND [TenantId] = {owner.TenantId})
             """, cancellationToken);
    }
}
