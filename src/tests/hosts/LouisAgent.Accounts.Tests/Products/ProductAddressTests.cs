using System.Net;
using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Accounts.Config;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Accounts.Tests.Products;

/// <summary>Under <c>/account</c> an address on no product's list answers nothing, whoever calls.</summary>
public class ProductAddressTests
{
    /// <summary>An address no product lists.</summary>
    private const string Elsewhere = "elsewhere.example";

    /// <summary>An account route the test maps, in place of Identity's own.</summary>
    private const string AccountPath = "/account/me";

    [TestCase(Elsewhere, AccountPath, HttpStatusCode.NotFound)]
    [TestCase("elsewhere.example", "/Account/me", HttpStatusCode.NotFound)]
    [TestCase("WWW.one.example:8080", AccountPath, HttpStatusCode.OK)]
    [TestCase(Elsewhere, "/health", HttpStatusCode.OK)]
    public async Task AnAccountRoute_AnswersOnlyAtAListedAddress(string host, string path, HttpStatusCode expected)
    {
        var products = new Dictionary<string, ProductOptions> { ["one"] = new() { Hosts = ["one.example"] } };
        await using var app = Build();
        app.UseProductAddresses(ProductHosts.Of(products));

        Assert.That(await StatusAsync(app, host, path), Is.EqualTo(expected));
    }

    /// <summary>
    /// The accounts' own middleware refuses first, so an unlisted address never reaches the database, and the products
    /// it refuses by are the host's settings.
    /// </summary>
    [Test]
    public async Task TheAccountsMiddleware_RefusesAnUnlistedAddress_BeforeTheDatabase()
    {
        var options = new AccountsOptions { SqlUrl = "Server=nowhere;Encrypt=true" };
        await using var app = Build(options);
        app.UseAccountMiddleware(app.Services.GetRequiredService<ProductHosts>());

        Assert.That(await StatusAsync(app, Elsewhere, AccountPath), Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// <summary>A small host, its settings naming one product, with accounts when options are given.</summary>
    private static WebApplication Build(AccountsOptions? options = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection([
            KeyValuePair.Create<string, string?>("Products:one:Hosts:0", "one.example")
        ]);
        if (options is not null) builder.AddLouisAgentAccounts(options);
        return builder.Build();
    }

    /// <summary>What the host answers a call at this address, with one account route and the health check.</summary>
    private static async Task<HttpStatusCode> StatusAsync(WebApplication app, string host, string path)
    {
        app.MapGet(AccountPath, () => "me");
        app.MapGet("/health", () => "ok");
        await app.StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Host = host;
        using var answer = await app.GetTestClient().SendAsync(request);
        return answer.StatusCode;
    }
}
