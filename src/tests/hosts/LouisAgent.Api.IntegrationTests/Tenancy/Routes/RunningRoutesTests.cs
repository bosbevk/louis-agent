using System.Net;
using System.Net.Http.Json;
using System.Text;
using LouisAgent.Abstractions.Tenancy.Routes;
using LouisAgent.Accounts.IntegrationTests.Endpoints.TwoFactor;
using LouisAgent.Accounts.Users;
using LouisAgent.Api.Contracts.Info;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.IntegrationTests.Tenancy.Operators;
using LouisAgent.Api.Testing.Routes;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using static LouisAgent.Api.IntegrationTests.Tenancy.TenancyHost;

namespace LouisAgent.Api.IntegrationTests.Tenancy.Routes;

/// <summary>
/// The doors of a host that runs with its real accounts, <c>/account</c> among its routes: each says who may call it,
/// and answers nobody, a customer, the operator at the customers' address and somebody else in the operator's tenant as
/// it says. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
[Category("Integration")]
public class RunningRoutesTests
{
    private const string Database = "louis_agent_test_routes";
    private static readonly string[] Named = ["olive"];

    private TenancyHost _host = null!;
    private string _olivesKey = "";

    /// <summary>
    /// Two starts, as on a new database: Olive sets up her code after the first, and the second finds her in the
    /// settings.
    /// </summary>
    [OneTimeSetUp]
    public async Task StartTwice()
    {
        Needed();
        await DropAsync(Database);
        await using (var first = await StartAsync(Database, operators: []))
        {
            await first.AddTenantAsync("acme", One);
            await first.AddPersonAsync("olive", "acme");
            await first.AddPersonAsync("ann", "acme");
            await first.AddPersonAsync("mia", "operator");
            using var olive = first.OpenBrowser();
            await olive.SignInAsync("olive");
            _olivesKey = (await olive.TurnCodeOnAsync()).SharedKey;
        }

        _host = await StartAsync(Database, operators: Named);
    }

    /// <summary>Stops the host and drops the database.</summary>
    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    /// <summary>Every route a request can be matched to, as the running host has them.</summary>
    private IReadOnlyList<RouteEndpoint> Routes =>
    [
        .. _host.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(route => route.Metadata.GetMetadata<ISuppressMatchingMetadata>() is not { SuppressMatching: true })
    ];

    /// <summary>
    /// No route is left unmarked, and under <c>/account</c> a route is for the signed-in where it needs the sign-in and
    /// for anyone where it doesn't.
    /// </summary>
    [Test]
    public void EveryRoute_SaysWhoMayCallIt()
    {
        var unmarked = Routes.Where(route => RouteAccessExtensions.CallersOf(route) == RouteCallers.None)
            .Select(ApiTestHost.DescribeRoute);
        var mismarked = Routes.Where(IsAccounts)
            .Where(route => RouteAccessExtensions.CallersOf(route) != (NeedsSignIn(route)
                ? RouteCallers.SignedIn
                : RouteCallers.Anyone))
            .Select(ApiTestHost.DescribeRoute);

        Assert.Multiple(() =>
        {
            Assert.That(Routes.Count(IsAccounts), Is.GreaterThan(20), "the accounts' routes are walked too");
            Assert.That(unmarked, Is.Empty);
            Assert.That(mismarked, Is.Empty);
        });
    }

    /// <summary>
    /// With nobody signed in, whatever isn't anyone's says to sign in, whether or not what was asked for exists.
    /// </summary>
    [Test]
    public async Task Nobody_IsToldToSignIn()
    {
        using var nobody = _host.OpenBrowser();

        var letIn = new List<string>();
        foreach (var route in Routes.Where(route =>
                     RouteAccessExtensions.CallersOf(route) != RouteCallers.Anyone))
        {
            using var answer = await CallAsync(nobody, route);
            if (answer.StatusCode != HttpStatusCode.Unauthorized) letIn.Add(ApiTestHost.DescribeRoute(route));
        }

        Assert.That(letIn, Is.Empty);
    }

    /// <summary>
    /// A customer finds the routes that are a member's, and of every other the words of a route that isn't there, the
    /// shared folder and git among them. The operator at the customers' address, second step and all, finds the same;
    /// somebody else in the operator's tenant finds none at the operator's.
    /// </summary>
    [Test]
    public async Task ASignedInPerson_FindsOnlyWhatIsTheirs()
    {
        using var ann = _host.OpenBrowser();
        await ann.SignInAsync("ann");
        using var olive = _host.OpenBrowser();
        await olive.SignInAsync("olive", Totp.Now(_olivesKey));
        using var mia = _host.OpenBrowser(WorkshopAddress);
        await mia.SignInAsync("mia");

        var wrong = new List<string>();
        foreach (var route in Routes.Where(route => ApiTestHost.ReadPattern(route).StartsWith("/v1/")))
        {
            var callers = RouteAccessExtensions.CallersOf(route);
            bool isAnyones = callers == RouteCallers.Anyone;
            bool isMembers = isAnyones || callers.HasFlag(RouteCallers.Member);
            (bool Ann, bool Olive, bool Mia) found = (await FindsAsync(ann, route), await FindsAsync(olive, route),
                await FindsAsync(mia, route));
            if (found != (isMembers, isMembers, isAnyones))
                wrong.Add($"{ApiTestHost.DescribeRoute(route)} ({callers}): {found}");
        }

        Assert.That(wrong, Is.Empty);
    }

    /// <summary>
    /// A token as Identity itself would seal one, for a person who may call these routes with their cookie, signs
    /// nobody in: not to the API, and not to the account.
    /// </summary>
    [TestCase(ScopePath)]
    [TestCase("/account/me")]
    public async Task ABearerFromLogin_OpensNothing(string path)
    {
        using var ann = _host.OpenBrowser();
        await ann.SignInAsync("ann");
        using var withTheCookie = await ann.SendAsync(HttpMethod.Get, path);
        using var program = _host.OpenBrowser();
        program.Headers["Authorization"] = $"Bearer {await SealTokenAsync("ann")}";

        using var withTheToken = await program.SendAsync(HttpMethod.Get, path);

        Assert.That((withTheCookie.StatusCode, withTheToken.StatusCode),
            Is.EqualTo((HttpStatusCode.OK, HttpStatusCode.Unauthorized)));
    }

    /// <summary>The key alone reads the identities' names, and neither a voice nor a pack of any.</summary>
    [Test]
    public async Task TheKeyAlone_ReadsTheIdentitiesNames()
    {
        using var program = _host.OpenBrowser();
        program.Headers["x-api-key"] = ApiKey;

        using var answer = await program.SendAsync(HttpMethod.Get, "/v1/identities");
        var rows = (await answer.Content.ReadFromJsonAsync<IdentitiesReply>(InfoJson.SnakeCase))!.Identities;

        Assert.That(rows.Select(row => (row.Name, row.Voice, row.Packs.Count)),
            Is.EqualTo(new[] { (TestAgent.Name, (string?)null, 0) }));
    }

    /// <summary>Whether a route is the accounts'.</summary>
    private static bool IsAccounts(RouteEndpoint route) => ApiTestHost.ReadPattern(route).StartsWith("/account");

    /// <summary>Whether ASP.NET itself asks for the sign-in before the route.</summary>
    private static bool NeedsSignIn(RouteEndpoint route) => route.Metadata.GetMetadata<IAuthorizeData>() is not null;

    /// <summary>Whether a route is there for whoever is signed in in this browser.</summary>
    private static async Task<bool> FindsAsync(TenancyBrowser browser, RouteEndpoint route)
    {
        using var answer = await CallAsync(browser, route);
        return !await RouteCall.IsNoRouteAsync(answer, RouteCall.PathOf(route));
    }

    /// <summary>Calls a route as the web app would, with an empty body where it takes one.</summary>
    private static Task<HttpResponseMessage> CallAsync(TenancyBrowser browser, RouteEndpoint route)
    {
        var method = RouteCall.MethodOf(route);
        var body = method == HttpMethod.Get ? null : new StringContent("{}", Encoding.UTF8, "application/json");
        return browser.SendAsync(method, RouteCall.PathOf(route), body);
    }

    /// <summary>Seals a token for a person with the host's own keys, under the names Identity seals its own.</summary>
    private async Task<string> SealTokenAsync(string person)
    {
        await using var scope = _host.Services.CreateAsyncScope();
        var signIns = scope.ServiceProvider.GetRequiredService<SignInManager<AccountUser>>();
        var user = await signIns.UserManager.FindByIdAsync(person);
        var principal = await signIns.CreateUserPrincipalAsync(user!);
        var lasts = new AuthenticationProperties { ExpiresUtc = _host.Clock.GetUtcNow().AddHours(1) };
        var ticket = new AuthenticationTicket(principal, lasts, $"{IdentityConstants.BearerScheme}:AccessToken");
        var sealer = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>().CreateProtector(
            typeof(BearerTokenDefaults).Namespace!, IdentityConstants.BearerScheme, "BearerToken");
        return new TicketDataFormat(sealer).Protect(ticket);
    }
}
