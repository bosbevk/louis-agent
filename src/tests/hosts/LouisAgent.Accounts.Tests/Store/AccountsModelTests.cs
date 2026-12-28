using LouisAgent.Accounts.Migrations;
using LouisAgent.Accounts.Store;
using LouisAgent.Accounts.Tenants;
using LouisAgent.Accounts.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace LouisAgent.Accounts.Tests.Store;

/// <summary>
/// The model the context builds, read without a server: an email and a user name each stand once in the whole table,
/// and a person is in a tenant by a membership of their own.
/// </summary>
public class AccountsModelTests
{
    private AccountsDbContext _context = null!;

    /// <summary>The model on the SQL Server provider, with an address nothing answers at; nothing connects.</summary>
    [SetUp]
    public void BuildTheModel() =>
        _context = new AccountsDbContext(AccountsDbContextFactory.Options("Server=nowhere;Encrypt=true"));

    [TearDown]
    public void CloseTheContext() => _context.Dispose();

    /// <summary>Both of Identity's indexes are on their one column, and both are unique.</summary>
    [TestCase("UserNameIndex", nameof(AccountUser.NormalizedUserName))]
    [TestCase("EmailIndex", nameof(AccountUser.NormalizedEmail))]
    public void AnIndexIdentityMade_IsUniqueAcrossTheTable(string name, string column)
    {
        var index = Entity<AccountUser>().GetIndexes().Single(i => i.GetDatabaseName() == name);

        Assert.Multiple(() =>
        {
            Assert.That(index.Properties.Select(p => p.Name), Is.EqualTo(new[] { column }));
            Assert.That(index.IsUnique, Is.True);
        });
    }

    /// <summary>The model is Identity's schema version 3, which has the passkey table.</summary>
    [Test]
    public void TheModel_HasThePasskeyTable() =>
        Assert.That(_context.Model.FindEntityType(typeof(IdentityUserPasskey<string>)), Is.Not.Null);

    /// <summary>
    /// A membership goes with its account, and a tenant with people or products in it isn't deleted from under them.
    /// </summary>
    [TestCase(typeof(Membership), typeof(AccountUser), DeleteBehavior.Cascade)]
    [TestCase(typeof(Membership), typeof(Tenant), DeleteBehavior.Restrict)]
    [TestCase(typeof(TenantProduct), typeof(Tenant), DeleteBehavior.Restrict)]
    public void ARow_PointsAtOneThatExists(Type row, Type pointsAt, DeleteBehavior whenThatGoes)
    {
        var key = _context.Model.FindEntityType(row)!.GetForeignKeys()
            .Single(k => k.PrincipalEntityType.ClrType == pointsAt);

        Assert.That(key.DeleteBehavior, Is.EqualTo(whenThatGoes));
    }

    /// <summary>The migrations make the model the code has, so a change to one without the other is seen here.</summary>
    [Test]
    public void TheModel_MatchesTheLastMigration() =>
        Assert.That(_context.Database.HasPendingModelChanges(), Is.False);

    /// <summary>There is no way back from many tenants to one, so the migration says so instead of losing any.</summary>
    [Test]
    public void GoingBack_IsRefused() =>
        Assert.That(() => new OneAccountManyTenants().DownOperations,
            Throws.TypeOf<NotSupportedException>().With.Message.Contains("the copy taken before the upgrade"));

    private IEntityType Entity<T>() => _context.Model.FindEntityType(typeof(T))!;
}
