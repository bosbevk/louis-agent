using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Accounts.Hosting;
using LouisAgent.Api.Config;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Guardrails.Auth;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;

namespace LouisAgent.Api.Tests.Tenancy;

/// <summary>
/// The address a request came in on names its product, and once a product is named an address on no list opens
/// nothing under <c>/v1</c> but to the key. Settings that can't be right stop the start, naming their key.
/// </summary>
public class ProductHostsTests
{
    private const string Key = "test-key";

    /// <summary>An address no product lists.</summary>
    private const string Elsewhere = "elsewhere.example";

    /// <summary>A customers' product and the operator's, as settings write them.</summary>
    private static readonly (string Name, string Value)[] TwoProducts =
    [
        ("Products:one:Hosts:0", "one.example"),
        ("Products:one:Hosts:1", "127.0.0.1"),
        ("Products:one:Hosts:2", "[::1]"),
        ("Products:one:OpenTenant", "home"),
        ("Products:two:Hosts:0", "WWW.Two.example:8443"),
        ("Products:two:Audience", "operator"),
        ("Products:two:Tenant", "acme"),
    ];

    /// <summary>An accounts database that is never reached: each of these starts is refused before it.</summary>
    private static readonly (string Name, string Value) Accounts =
        ("Accounts:SqlUrl", "Server=tcp:127.0.0.1,1;Connect Timeout=1;Encrypt=false;ConnectRetryCount=0");

    [TestCase("one.example", "one")]
    [TestCase("ONE.Example:8080", "one")]
    [TestCase("www.one.example", "one")]
    [TestCase("127.0.0.1:5081", "one")]
    [TestCase("[::1]:5081", "one")]
    [TestCase("two.example", "two")]
    public void AHost_NamesItsProduct(string host, string product) =>
        Assert.That(Listed().ProductOf(host), Is.EqualTo(product));

    [TestCase("elsewhere.example")]
    [TestCase("app.one.example")]
    [TestCase("one.example.")]
    [TestCase("www.www.one.example")]
    [TestCase("[::2]")]
    [TestCase("")]
    [TestCase(null)]
    public void AnAddressOnNoList_NamesNoProduct(string? host) => Assert.That(Listed().ProductOf(host), Is.Null);

    [TestCase("GET", "limits", false)]
    [TestCase("GET", "limits", true)]
    [TestCase("POST", "sessions", false)]
    [TestCase("POST", "sessions", true)]
    [TestCase("GET", "no-such-route", false)]
    public async Task AnUnknownHost_OpensNothing(string method, string route, bool signedIn)
    {
        await using var app = await StartAsync(TwoProducts, signedIn);

        using var answer = await SendAsync(app, new HttpMethod(method), Elsewhere, $"/v1/{route}");
        string body = await answer.Content.ReadAsStringAsync();

        Assert.Multiple(() =>
        {
            Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(body, Does.Contain($"This API has no route /v1/{route}."));
        });
    }

    /// <summary>The control: at a listed address a signed-in person is answered as before.</summary>
    [Test]
    public async Task AtAListedAddress_ASignedInPersonIsAnswered()
    {
        await using var app = await StartAsync(TwoProducts, signedIn: true);

        using var limits = await SendAsync(app, HttpMethod.Get, "one.example", "/v1/limits");
        using var opened = await SendAsync(app, HttpMethod.Post, "one.example", "/v1/sessions");

        Assert.Multiple(() =>
        {
            Assert.That(limits.IsSuccessStatusCode, limits.StatusCode.ToString);
            Assert.That(opened.IsSuccessStatusCode, opened.StatusCode.ToString);
        });
    }

    /// <summary>A visitor at an address on no list is not let in by the door, and is not counted by it.</summary>
    [Test]
    public async Task AVisitorAtAnUnknownHost_IsNotCounted()
    {
        var door = new OpenDoorOptions
        {
            Identities = [TestAgent.Identity.Name],
            SessionsPerDay = 1
        };
        await using var app = await StartAsync(TwoProducts, door: door);
        var opening = new Dictionary<string, string> { ["identity"] = TestAgent.Identity.Name };

        using var elsewhere = await SendAsync(app, HttpMethod.Post, Elsewhere, "/v1/sessions", body: opening);
        using var listed = await SendAsync(app, HttpMethod.Post, "one.example", "/v1/sessions", body: opening);

        Assert.Multiple(() =>
        {
            Assert.That(elsewhere.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(listed.IsSuccessStatusCode, listed.StatusCode.ToString);
        });
    }

    /// <summary>Our own programs call at inside addresses no product lists, with the key.</summary>
    [TestCase("GET", "/v1/limits")]
    [TestCase("POST", "/v1/sessions")]
    public async Task TheKey_WorksAtAnInsideAddress(string method, string path)
    {
        await using var app = await StartAsync(TwoProducts);

        using var answer = await SendAsync(app, new HttpMethod(method), "api:8080", path, key: Key);

        Assert.That(answer.IsSuccessStatusCode, answer.StatusCode.ToString);
    }

    /// <summary>The address is the request's own host: a header a caller adds names no product.</summary>
    [Test]
    public async Task AForwardedHostHeader_NamesNoProduct()
    {
        await using var app = await StartAsync(TwoProducts);

        using var answer = await SendAsync(app, HttpMethod.Get, Elsewhere, "/v1/limits",
            forwardedHost: "one.example");

        Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// <summary>A health probe calls by whatever name the machine has.</summary>
    [Test]
    public async Task TheHealthCheck_AnswersAtAnyAddress()
    {
        await using var app = await StartAsync(TwoProducts);

        using var answer = await SendAsync(app, HttpMethod.Get, Elsewhere, "/health");

        Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>With no product named the API is as it was: an address is just an address.</summary>
    [Test]
    public async Task WithNoProductNamed_AnyAddressIsAnsweredAsBefore()
    {
        await using var app = await StartAsync([], signedIn: true);

        using var opened = await SendAsync(app, HttpMethod.Post, Elsewhere, "/v1/sessions");

        Assert.That(opened.IsSuccessStatusCode, opened.StatusCode.ToString);
    }

    [Test]
    public void AnOperatorsProductWithAnOpenTenant_StopsTheStart() =>
        AssertStops("Products:two:OpenTenant", ("Products:two:Hosts:0", "two.example"),
            ("Products:two:Audience", "operator"), ("Products:two:Tenant", "acme"),
            ("Products:two:OpenTenant", "home"));

    [Test]
    public void AnOperatorsProductWithNoTenant_StopsTheStart() =>
        AssertStops("Products:two:Tenant", ("Products:two:Hosts:0", "two.example"),
            ("Products:two:Audience", "operator"));

    /// <summary>
    /// The operator's tenant is nobody's open tenant, or whoever registers at a customers' address would join it. The
    /// refusal names both settings.
    /// </summary>
    [TestCase("Products:one:OpenTenant")]
    [TestCase("Products:two:Tenant")]
    public void AnOpenTenantThatIsTheOperators_StopsTheStart(string named) =>
        AssertStops(named, ("Products:one:Hosts:0", "one.example"), ("Products:one:OpenTenant", " workshop "),
            ("Products:two:Hosts:0", "two.example"), ("Products:two:Audience", "operator"),
            ("Products:two:Tenant", "workshop"));

    /// <summary>A customers' product names no tenant of its own.</summary>
    [Test]
    public void ACustomersProductWithATenant_StopsTheStart() =>
        AssertStops("Products:one:Tenant", ("Products:one:Hosts:0", "one.example"), ("Products:one:Tenant", "home"));

    /// <summary>A product with no address could never be reached.</summary>
    [Test]
    public void AProductWithNoAddress_StopsTheStart() =>
        AssertStops("Products:one:Hosts", ("Products:one:OpenTenant", "home"));

    [TestCase("https://one.example")]
    [TestCase("one.example/chat")]
    [TestCase("*.one.example")]
    [TestCase("one.example.")]
    [TestCase("fe80::1")]
    [TestCase(" ")]
    public void AnAddressThatIsNoHostName_StopsTheStart(string address) =>
        AssertStops("Products:one:Hosts", ("Products:one:Hosts:0", address));

    /// <summary>Two products can't share an address, however each writes it.</summary>
    [Test]
    public void AnAddressOnTwoProducts_StopsTheStart() =>
        AssertStops("Products:two:Hosts", ("Products:one:Hosts:0", "one.example"),
            ("Products:two:Hosts:0", "WWW.One.example:443"));

    [TestCase("my product", "OpenTenant", "home", "Products:my product")]
    [TestCase("one", "OpenTenant", "My Home", "Products:one:OpenTenant")]
    public void AnIdThatIsNoPlainName_StopsTheStart(string product, string setting, string tenant, string named) =>
        AssertStops(named, ($"Products:{product}:Hosts:0", "one.example"),
            ($"Products:{product}:{setting}", tenant));

    /// <summary>An id with no room where the accounts keep it is refused by its setting, before any database.</summary>
    [TestCase(65, 4, "customers", "OpenTenant", "Products:{0}")]
    [TestCase(3, 65, "customers", "OpenTenant", "Products:{0}:OpenTenant")]
    [TestCase(3, 65, "operator", "Tenant", "Products:{0}:Tenant")]
    public void AnIdTooLongToKeep_StopsTheStart(int product, int tenant, string audience, string setting, string named)
    {
        string id = new('p', product);

        AssertStops($"{string.Format(named, id)} is an id of 65 characters, and an id has room for 64.",
            ($"Products:{id}:Hosts:0", "one.example"), ($"Products:{id}:Audience", audience),
            ($"Products:{id}:{setting}", new string('t', tenant)));
    }

    /// <summary>The control: ids that just fit are taken.</summary>
    [Test]
    public void AnIdThatJustFits_IsTaken()
    {
        string longest = new('a', 64);
        var product = new ProductOptions
        {
            Hosts = ["one.example"],
            OpenTenant = longest
        };

        Assert.That(ProductHosts.Of(new Dictionary<string, ProductOptions> { [longest] = product }).Products.Keys,
            Is.EqualTo(new[] { longest }));
    }

    /// <summary>With the key check off a wrong product still stops the start.</summary>
    [Test]
    public async Task WithTheKeyCheckOff_AWrongProductStillStopsTheStart()
    {
        await using var app = HostWith(agent => agent.Api(), ("Api:ApiKey", ""), ("Api:Auth", "off"),
            ("Products:one:OpenTenant", "home"));

        Assert.That(() => app.UseLouisAgent(),
            Throws.InvalidOperationException.With.Message.Contains("Products:one:Hosts"));
    }

    [Test]
    public async Task NoProduct_StopsTheStart()
    {
        await using var app = HostWith(agent => agent.Api().Accounts(), ("Api:ApiKey", Key), Accounts);

        Assert.That(() => app.UseLouisAgent(),
            Throws.InvalidOperationException.With.Message.Contains(ProductOptions.Section));
    }

    [Test]
    public async Task AccountsAndTheDoor_StopTheStart()
    {
        await using var app = HostWith(agent => agent.Api().Accounts(),
            [("Api:ApiKey", Key), ("Api:Door:Identities:0", TestAgent.Identity.Name), Accounts, .. TwoProducts]);

        Assert.That(() => app.UseLouisAgent(),
            Throws.InvalidOperationException.With.Message.Contains("Api:Door:Identities"));
    }

    /// <summary>The lookup made from the two products, as the host makes it from its settings.</summary>
    private static ProductHosts Listed()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(Pairs(TwoProducts)).Build();
        return ProductHosts.Of(configuration.GetSection(ProductOptions.Section)
            .Get<Dictionary<string, ProductOptions>>());
    }

    /// <summary>Settings as configuration takes them.</summary>
    private static IEnumerable<KeyValuePair<string, string?>> Pairs(
        IEnumerable<(string Name, string Value)> settings) =>
        settings.Select(setting => KeyValuePair.Create<string, string?>(setting.Name, setting.Value));

    /// <summary>The API with a key, these settings, and a signed-in person before the gate when asked.</summary>
    private static async Task<WebApplication> StartAsync((string Name, string Value)[] settings,
        bool signedIn = false, OpenDoorOptions? door = null)
    {
        var app = ApiTestHost.Build(apiKey: Key, openDoor: door,
            services: (builder, _) => builder.Configuration.AddInMemoryCollection(Pairs(settings)),
            beforeTheGate: signedIn ? SignIn : null);
        await app.StartAsync();
        return app;
    }

    /// <summary>A request at this address, as a browser app makes it, with the key or a header when given.</summary>
    private static async Task<HttpResponseMessage> SendAsync(WebApplication app, HttpMethod method, string host,
        string path, string? key = null, object? body = null, string? forwardedHost = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Host = host;
        request.Headers.Add(HostAuth.RequestedWithHeader, HostAuth.RequestedWithWeb);
        if (key is not null) request.Headers.Add("x-api-key", key);
        if (forwardedHost is not null) request.Headers.Add("X-Forwarded-Host", forwardedHost);
        if (method == HttpMethod.Post) request.Content = JsonContent.Create(body ?? new Dictionary<string, string>());
        return await app.GetTestClient().SendAsync(request);
    }

    /// <summary>The person the accounts' cookie would have signed in.</summary>
    private static void SignIn(IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            var claim = new Claim(ClaimTypes.NameIdentifier, "ann");
            context.User = new ClaimsPrincipal(new ClaimsIdentity([claim], "cookie"));
            return next(context);
        });

    /// <summary>The API doesn't start on these settings, and says the key that is wrong.</summary>
    private static void AssertStops(string named, params (string Name, string Value)[] settings) =>
        Assert.That(
            () => ApiTestHost.Build(apiKey: Key,
                services: (builder, _) => builder.Configuration.AddInMemoryCollection(Pairs(settings))),
            Throws.InvalidOperationException.With.Message.Contains(named));

    /// <summary>A web host on the builder, on a test server, with these settings in its configuration.</summary>
    private static WebApplication HostWith(Action<LouisAgentBuilder> parts,
        params (string Name, string Value)[] settings)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(Pairs(settings));
        builder.AddLouisAgent(parts);
        return builder.Build();
    }
}
