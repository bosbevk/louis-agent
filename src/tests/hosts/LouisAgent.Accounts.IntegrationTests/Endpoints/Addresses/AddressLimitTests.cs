using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using static LouisAgent.Accounts.IntegrationTests.ScriptedProvider;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Endpoints.Addresses;

/// <summary>
/// An email address is at most 256 characters, on every route that takes one: a longer one gets the same answer
/// everywhere, whatever its characters, and one within it is taken as it always was. Runs when
/// <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class AddressLimitTests
{
    private const string Database = "puls_accounts_test_addresses";

    /// <summary>The refusal, whole.</summary>
    private const string Refusal =
        """{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"One or more validation errors occurred.","status":400,"errors":{"Email":["An email address is at most 256 characters."]}}""";

    private AccountsTestHost _host = null!;

    [OneTimeSetUp]
    public async Task StartWithSomebodySignedIn()
    {
        Needed();
        await using (var db = Open(Database))
            await db.Database.EnsureDeletedAsync();
        _host = await AccountsTestHost.StartAsync(Database, map: app =>
        {
            app.Use(AnswerAsAServerDoes);
            ScriptedProvider.Map(app);
        });
        await _host.SignUpAsync(AddressRoute.SignedIn, AddressRoute.Password);
    }

    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    /// <summary>One character too many, or far too many, in plain letters or with an accent: refused alike.</summary>
    [Test]
    public async Task AnAddressOverTheLimit_GetsTheSameAnswerOnEveryRoute(
        [ValueSource(typeof(AddressRoute), nameof(AddressRoute.All))] object route,
        [Values(257, 5000)] int length, [Values] bool accented)
    {
        using var answer = await ((AddressRoute)route).SendAsync(_host, Address(length, accented));

        string body = await answer.Content.ReadAsStringAsync();
        Assert.That((int)answer.StatusCode, Is.EqualTo(400));
        Assert.That(body, Is.EqualTo(Refusal));
    }

    /// <summary>
    /// An address whose letters are written as two when it is normalized is measured in that form, which the database
    /// keeps too, so it gets the same answer.
    /// </summary>
    [Test]
    public async Task AnAddressThatIsOverTheLimitOnceNormalized_GetsTheSameAnswer(
        [ValueSource(typeof(AddressRoute), nameof(AddressRoute.All))] object route)
    {
        string address = Guid.NewGuid().ToString("N")[..20] + new string('\u0958', 120) + "@example.com";

        using var answer = await ((AddressRoute)route).SendAsync(_host, address);

        string body = await answer.Content.ReadAsStringAsync();
        Assert.That((int)answer.StatusCode, Is.EqualTo(400));
        Assert.That(body, Is.EqualTo(Refusal));
    }

    /// <summary>An address at the limit, and a short one with an accent, get the answer the route always gave.</summary>
    [Test]
    public async Task AnAddressWithinTheLimit_IsTaken(
        [ValueSource(typeof(AddressRoute), nameof(AddressRoute.All))] object route,
        [Values(40, 256)] int length, [Values] bool accented)
    {
        var asked = (AddressRoute)route;
        using var answer = await asked.SendAsync(_host, Address(length, accented));

        string body = await answer.Content.ReadAsStringAsync();
        Assert.That((int)answer.StatusCode, Is.EqualTo(accented ? asked.AnswerForAccented : asked.AnswerForPlain));
        Assert.That(body, Does.Not.Contain("at most"));
    }

    /// <summary>
    /// A provider's browser is sent to the sign-in page for an address over the limit, as for one no account can be
    /// made for, and signed in for a plain one within it.
    /// </summary>
    [TestCase(40, false, "/gesels")]
    [TestCase(256, false, "/gesels")]
    [TestCase(40, true, "/login?failed=external")]
    [TestCase(256, true, "/login?failed=external")]
    [TestCase(257, false, "/login?failed=external")]
    [TestCase(257, true, "/login?failed=external")]
    [TestCase(5000, true, "/login?failed=external")]
    public async Task AProvidersAddress_IsHeldToTheSameLimit(int length, bool accented, string landing)
    {
        var said = ScriptedAnswer.Proving("google", Guid.NewGuid().ToString("N"), Address(length, accented));

        using var back = await ComeBackAsync(_host.NewBrowser(), said);

        Assert.That(back.StatusCode, Is.EqualTo(HttpStatusCode.Found));
        Assert.That(back.Headers.Location?.ToString(), Is.EqualTo(landing));
    }

    /// <summary>A browser that follows a link with an address over the limit lands on the web's page, failed.</summary>
    [Test]
    public async Task ABrowsersLink_WithAnAddressOverTheLimit_LandsOnThePage([Values] bool accented)
    {
        string link = await AddressRoute.ChangeLinkAsync(_host, Address(257, accented));
        using var browser = _host.PlainClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, link);
        request.Headers.Accept.ParseAdd("text/html");

        using var answer = await browser.SendAsync(request);

        Assert.That(answer.Headers.Location?.ToString(), Is.EqualTo("/confirm-email?failed=true"));
    }

    /// <summary>A new address of exactly this many characters, all plain letters or with accented ones.</summary>
    private static string Address(int length, bool accented)
    {
        const string domain = "@example.com";
        string own = Guid.NewGuid().ToString("N")[..20];
        return own + new string(accented ? 'é' : 'a', length - own.Length - domain.Length) + domain;
    }

    /// <summary>A request whose handler throws is a 500, as on a server; the test server would throw it here.</summary>
    private static async Task AnswerAsAServerDoes(HttpContext context, RequestDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (Exception error) when (!context.Response.HasStarted)
        {
            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsync($"{error.GetType().Name}: {error.GetBaseException().Message}");
        }
    }
}
