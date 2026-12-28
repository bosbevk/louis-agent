using LouisAgent.Accounts.Contracts;
using Microsoft.EntityFrameworkCore;
using static LouisAgent.Api.IntegrationTests.Tenancy.TenancyHost;

namespace LouisAgent.Api.IntegrationTests.Tenancy;

/// <summary>
/// A site people join by invitation: once its setting names no tenant for new accounts, the people it has stay in, and
/// a new account is in no tenant. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class ByInvitationTests
{
    private const string Database = "louis_agent_test_by_invitation";

    /// <summary>Starts from no database at all.</summary>
    [OneTimeSetUp]
    public async Task StartFromNothing()
    {
        Needed();
        await DropAsync(Database);
    }

    /// <summary>Drops the database.</summary>
    [OneTimeTearDown]
    public Task Drop() => DropAsync(Database);

    /// <summary>
    /// One start names the tenant, and the next leaves the setting empty: whoever registered at the first still gets
    /// in, and whoever registers at the second doesn't.
    /// </summary>
    [Test]
    public async Task OnceTheSettingIsEmptied_AnOldMemberGetsIn_AndANewAccountDoesNot()
    {
        string whileNamed;
        await using (var before = await StartAsync(Database, openTenant: "club"))
            whileNamed = await RegisterAndReadScopeAsync(before, "olive");

        await using var after = await StartAsync(Database);
        string newcomer = await RegisterAndReadScopeAsync(after, "nina");
        using var browser = after.OpenBrowser();
        await browser.SignInAsync("olive");

        Assert.Multiple(async () =>
        {
            Assert.That(whileNamed, Is.EqualTo("one/club"));
            Assert.That(await browser.ReadScopeAsync(), Is.EqualTo("one/club"));
            Assert.That(newcomer, Is.EqualTo("404"));
        });
    }

    /// <summary>Makes an account at the first product, signs it in, and says whose work its call is.</summary>
    private static async Task<string> RegisterAndReadScopeAsync(TenancyHost host, string person)
    {
        using var browser = host.OpenBrowser();
        using var made = await browser.SendAsync(HttpMethod.Post, "/account/register",
            new RegisterBody(EmailOf(person), Password));
        made.EnsureSuccessStatusCode();

        // The confirmation mail's link is Identity's own; here the row says it was followed.
        await host.ChangeAsync(async db =>
            (await db.Users.SingleAsync(user => user.Email == EmailOf(person))).EmailConfirmed = true);
        await browser.SignInAsync(person);
        return await browser.ReadScopeAsync();
    }
}
