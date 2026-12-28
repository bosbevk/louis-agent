using System.Net;
using System.Security.Claims;
using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Abstractions.Tenancy.Operators;
using LouisAgent.Api.Endpoints.Admin;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Tests.Tenancy;
using LouisAgent.Core.Guardrails.Auth;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LouisAgent.Api.Tests.Endpoints.Admin;

/// <summary>
/// The admin's mark opens a route only together with the admin group's door, and every part of the API answers the same
/// to whether a host has accounts, whichever half of them a program put in.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public class AdminDoorTests
{
    private const string Key = "test-key", AdminKey = "admin-secret";

    /// <summary>A route of the admin group, and two that carry its mark outside it, under <c>/v1</c> and not.</summary>
    private const string InTheGroup = "/v1/admin/probe", Beside = "/v1/beside", Outside = "/outside";

    /// <summary>Which of the accounts' two questions a program can answer.</summary>
    public enum Accounts
    {
        None,
        Tenants,
        Operators,
        Both
    }

    /// <summary>On a host without accounts the admin key opens the group's routes, and no key one outside it.</summary>
    [TestCase(InTheGroup, HttpStatusCode.OK)]
    [TestCase(Beside, HttpStatusCode.NotFound)]
    [TestCase(Outside, HttpStatusCode.NotFound)]
    public async Task WithoutAccounts_TheMarkOpensOnlyInTheGroup(string path, HttpStatusCode expected)
    {
        await using var app = await StartAsync(Accounts.None);

        Assert.That(await AskAsync(app, path, AdminKey), Is.EqualTo(expected));
        Assert.That(await AskAsync(app, path, Key), Is.Not.EqualTo(HttpStatusCode.OK));
        Assert.That(await AskAsync(app, path), Is.Not.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>With the key check off the mark opens nothing outside the group either.</summary>
    [TestCase(InTheGroup, HttpStatusCode.OK)]
    [TestCase(Beside, HttpStatusCode.NotFound)]
    [TestCase(Outside, HttpStatusCode.NotFound)]
    public async Task WithTheKeyCheckOff_TheMarkOpensOnlyInTheGroup(string path, HttpStatusCode expected)
    {
        await using var app = await StartAsync(Accounts.None, isKeyChecked: false);

        Assert.That(await AskAsync(app, path, AdminKey), Is.EqualTo(expected));
    }

    /// <summary>
    /// On a host with accounts, whichever half it has, no key opens a route with the admin's mark, in the group or
    /// outside it, nor does a customer's sign-in.
    /// </summary>
    [Test]
    public async Task WithAccounts_NoKeyOpensOne(
        [Values(Accounts.Tenants, Accounts.Operators, Accounts.Both)] Accounts accounts,
        [Values(InTheGroup, Beside, Outside)] string path)
    {
        await using var app = await StartAsync(accounts);

        Assert.That(await AskAsync(app, path, AdminKey), Is.EqualTo(HttpStatusCode.Unauthorized), "the admin key");
        Assert.That(await AskAsync(app, path, Key), Is.EqualTo(HttpStatusCode.Unauthorized), "the agent's key");
        Assert.That(await AskAsync(app, path), Is.EqualTo(HttpStatusCode.Unauthorized), "nobody");
        Assert.That(await AskAsync(app, path, person: PlayedTenants.Ann), Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// <summary>The operator comes in at the group's routes, and outside it where the accounts know them.</summary>
    [TestCase(Accounts.Both, InTheGroup, HttpStatusCode.OK)]
    [TestCase(Accounts.Both, Beside, HttpStatusCode.OK)]
    [TestCase(Accounts.Both, Outside, HttpStatusCode.OK)]
    [TestCase(Accounts.Operators, InTheGroup, HttpStatusCode.OK)]
    [TestCase(Accounts.Operators, Beside, HttpStatusCode.NotFound)]
    [TestCase(Accounts.Tenants, InTheGroup, HttpStatusCode.NotFound)]
    [TestCase(Accounts.Tenants, Beside, HttpStatusCode.NotFound)]
    public async Task WithAccounts_TheOperatorComesIn(Accounts accounts, string path, HttpStatusCode expected)
    {
        await using var app = await StartAsync(accounts);

        Assert.That(await AskAsync(app, path, person: PlayedTenants.Olive), Is.EqualTo(expected));
    }

    /// <summary>Starts a host with the gate, these accounts, and three routes with the admin's mark.</summary>
    private static async Task<WebApplication> StartAsync(Accounts accounts, bool isKeyChecked = true)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        if (accounts != Accounts.None) PlayedTenants.AddTo(builder.Services);
        if (accounts == Accounts.Tenants) builder.Services.RemoveAll<IOperatorAccess>();
        if (accounts == Accounts.Operators) builder.Services.RemoveAll<ITenantAccess>();

        var app = builder.Build();
        app.Use((context, next) =>
        {
            if (context.Request.Headers["x-test-person"].FirstOrDefault() is { } person)
                context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, person)],
                    "cookie"));
            return next(context);
        });
        if (isKeyChecked) app.UseAgentKey(Key);
        else app.UseNoKey();
        app.MapGroup("/v1").MapAdminGroup(AdminKey).MapGet("/probe", () => "in");
        app.MapGet(Beside, () => "in").WithAccess(RouteAccess.AdminKey);
        app.MapGet(Outside, () => "in").WithAccess(RouteAccess.AdminKey);
        await app.StartAsync();
        return app;
    }

    /// <summary>Asks a route with a key, as a person on the web's own call, or as nobody.</summary>
    private static async Task<HttpStatusCode> AskAsync(WebApplication app, string path, string? key = null,
        string? person = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        bool hasAccounts = app.Services.GetService<ProductHosts>() is not null;
        if (hasAccounts) request.Headers.Host = PlayedTenants.OperatorsAddress;
        if (key is not null) request.Headers.Add("x-api-key", key);
        if (person is not null)
        {
            request.Headers.Add("x-test-person", person);
            request.Headers.Add(HostAuth.RequestedWithHeader, HostAuth.RequestedWithWeb);
        }

        using var client = app.GetTestClient();
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }
}
