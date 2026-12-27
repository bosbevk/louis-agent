using System.Net;
using static LouisAgent.Accounts.IntegrationTests.ScriptedProvider;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Endpoints;

/// <summary>
/// The redirect itself after a provider's sign-in: the header holds a path of this site, and home for anything else.
/// Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class ReturnAddressTests
{
    private const string Database = "puls_accounts_test_return";
    private AccountsTestHost _host = null!;

    [OneTimeSetUp]
    public async Task Start()
    {
        Needed();
        await using (var db = Open(Database))
            await db.Database.EnsureDeletedAsync();
        _host = await AccountsTestHost.StartAsync(Database, map: Map);
    }

    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    [TestCase("/gesels?a=1#deel", "/gesels?a=1#deel")]
    [TestCase("./", "/./")]
    [TestCase("/ge\u00EBrf", "/ge%C3%ABrf")]
    [TestCase("/\\x.test", "/")]
    [TestCase("//x.test", "/")]
    [TestCase("/\t/x.test", "/")]
    [TestCase("https://x.test", "/")]
    public async Task TheCallback_SendsTheBrowser_ToAPathOfOurs(string returnUrl, string expected)
    {
        using var browser = _host.NewBrowser();
        var answer = ScriptedAnswer.Proving("google", "returning", "returning@example.com");

        using var back = await ComeBackAsync(browser, answer, returnUrl);

        // Read as it was sent: the client's own Location is parsed and encoded again.
        Assert.That(back.StatusCode, Is.EqualTo(HttpStatusCode.Found));
        Assert.That(back.Headers.NonValidated["Location"].ToString(), Is.EqualTo(expected));
    }
}
