using System.Net;
using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Mail;
using LouisAgent.Accounts.Messages.Holes.Store;
using LouisAgent.Accounts.Products;
using LouisAgent.Accounts.Store;
using LouisAgent.Accounts.Tenants;
using LouisAgent.Accounts.Users;
using LouisAgent.Testing.Logging;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Accounts.Tests;

/// <summary>
/// Without a database the three calls are a quiet no: the host runs, and no account route exists. With one, the
/// routes refuse to map until the middleware is in. And what the start says of a tenant left without a product.
/// </summary>
public class AccountsStartupTests
{
    /// <summary>A database address nothing listens at, which a start gives up on at once.</summary>
    private const string Unreachable =
        "Server=tcp:127.0.0.1,1;Connect Timeout=1;Encrypt=false;ConnectRetryCount=0";

    private static WebApplication Build(AccountsOptions options, ProductHosts? products = null, KeptLog? log = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseTestServer();
        if (products is not null) builder.Services.AddSingleton(products);
        if (log is not null) builder.Logging.AddProvider(log);
        builder.AddLouisAgentAccounts(options);
        return builder.Build();
    }

    /// <summary>With no database the host still comes up, and has no account route.</summary>
    [Test]
    public async Task WithNoDatabase_TheHostRuns_AndHasNoAccountRoute()
    {
        var app = Build(new AccountsOptions());
        app.UseLouisAgentAccounts(ChildAccount.Host);
        app.MapLouisAgentAccounts();
        await app.StartAsync();

        using var response = await app.GetTestClient().PostAsync("/account/register", null);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await app.StopAsync();
    }

    /// <summary>
    /// A program that forgot the middleware is told so before it listens, not by an account with no product later.
    /// </summary>
    [Test]
    public void WithADatabase_MappingBeforeUse_Refuses()
    {
        var accounts = new AccountsOptions { SqlUrl = "Server=nowhere;Encrypt=true" };
        var app = Build(accounts);

        var refused = Assert.Throws<InvalidOperationException>(() => app.MapLouisAgentAccounts());

        Assert.That(refused!.Message, Does.StartWith("Call UseLouisAgentAccounts before MapLouisAgentAccounts"));
    }

    /// <summary>Each tenant whose people have no product gets its own warning, saying what to do about it.</summary>
    [Test]
    public void ATenantWithMembersAndNoProduct_IsLogged()
    {
        var log = new KeptLog();

        ProductTenants.LogWithoutProduct(
            [new TenantWithoutProductHoles("home", 1), new TenantWithoutProductHoles("acme", 12)], log);

        var warnings = log.LinesFrom(LogLevel.Warning);
        Assert.That(warnings, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(warnings[0], Does.StartWith("The tenant home has 1 member(s) and no product."));
            Assert.That(warnings[1], Does.StartWith("The tenant acme has 12 member(s) and no product."));
            Assert.That(warnings, Has.All.Contains("Products").And.All.Contains("OpenTenant"));
            Assert.That(warnings, Has.All.EndsWith(
                "If nobody may join by registering, empty OpenTenant again after that start."));
        });
    }

    /// <summary>
    /// A host nobody can be the operator of says so, in one line that counts both things it takes; one with both says
    /// nothing. A blank id names nobody.
    /// </summary>
    [TestCase("customers", "", "0 product(s) have the operator as their Audience, and Accounts:Operators names 0")]
    [TestCase("customers", "an-id", "0 product(s) have the operator as their Audience, and Accounts:Operators names 1")]
    [TestCase("operator", " ", "1 product(s) have the operator as their Audience, and Accounts:Operators names 0")]
    [TestCase("operator", "an-id", null)]
    public void NoOperatorsDoor_IsLogged(string audience, string named, string? said)
    {
        var log = new KeptLog();
        var product = new ProductOptions { Hosts = ["localhost"] };
        if (audience == "operator") (product.Audience, product.Tenant) = (ProductAudience.Operator, "operator");
        var products = ProductHosts.Of(new Dictionary<string, ProductOptions> { ["test"] = product });
        var app = Build(new AccountsOptions { SqlUrl = Unreachable, Operators = [named] }, products, log);

        // The start goes no further than the database, which isn't there, and says this before it.
        Assert.That(() => app.UseLouisAgentAccounts(ChildAccount.Host), Throws.Exception);

        var lines = log.LinesFrom(LogLevel.Warning).Where(line => line.StartsWith("Nobody can use")).ToList();
        Assert.That(lines, Has.Count.EqualTo(said is null ? 0 : 1));
        if (said is not null) Assert.That(lines[0], Does.Contain(said));
    }

    /// <summary>The mail seam resolves to the log sender, and the store to ours, from the services alone.</summary>
    [Test]
    public void WithADatabase_TheServicesAreOurs()
    {
        var accounts = new AccountsOptions { SqlUrl = "Server=nowhere;Encrypt=true" };
        var app = Build(accounts);
        using var scope = app.Services.CreateScope();

        Assert.Multiple(() =>
        {
            Assert.That(scope.ServiceProvider.GetRequiredService<IEmailSender<AccountUser>>(),
                Is.TypeOf<LogEmailSender>());
            Assert.That(scope.ServiceProvider.GetRequiredService<IUserStore<AccountUser>>(),
                Is.TypeOf<AccountUserStore>());
            Assert.That(scope.ServiceProvider.GetRequiredService<CurrentProduct>().IsSet, Is.False,
                "a request's product is its address's, so none is known before one");
        });
    }
}
