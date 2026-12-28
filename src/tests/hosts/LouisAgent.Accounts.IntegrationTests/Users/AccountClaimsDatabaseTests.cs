using System.Security.Claims;
using LouisAgent.Accounts.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Users;

/// <summary>
/// The sign-in's claims say who a person is and nothing of where they may work, since a claim is made once and a
/// tenant is asked for on every request. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class AccountClaimsDatabaseTests
{
    private const string Database = "puls_accounts_test_claims";
    private AccountsTestHost _host = null!;

    /// <summary>Starts a host with a route that lists the claims, and signs in Ann, of the open tenant.</summary>
    [OneTimeSetUp]
    public async Task StartSignedIn()
    {
        Needed();
        await using (var db = Open(Database))
            await db.Database.EnsureDeletedAsync();
        _host = await AccountsTestHost.StartAsync(Database, map: app => app.MapGet("/whoami",
            (ClaimsPrincipal ann) => string.Join('\n', ann.Claims.Select(claim => $"{claim.Type}={claim.Value}"))));
        await _host.SignUpAsync("ann@example.com", "Long-enough-1");
    }

    /// <summary>Stops the host and drops its database.</summary>
    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    /// <summary>The claims name the person, and neither the tenant they are in nor the product.</summary>
    [Test]
    public async Task TheClaims_SayWho_AndNameNoTenant()
    {
        await using var db = Open(Database);
        var ann = await db.Users.SingleAsync(u => u.NormalizedEmail == "ANN@EXAMPLE.COM");

        string[] claims = (await _host.Client.GetStringAsync("/whoami")).Split('\n');

        Assert.Multiple(() =>
        {
            Assert.That(claims, Does.Contain($"{ClaimTypes.NameIdentifier}={ann.Id}"));
            Assert.That(claims.Where(claim => claim.StartsWith($"{AccountClaims.Tenant}=", StringComparison.Ordinal) ||
                                              claim.EndsWith("=home", StringComparison.Ordinal)), Is.Empty);
        });
    }
}
