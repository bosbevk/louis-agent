using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Hosting;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Testing.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Accounts.Tests.Hosting;

/// <summary>
/// The accounts as a part of the builder's host: their middleware sits before the key check, so a signed-in person
/// is known first, and with no database the host still comes up, with no account route.
/// </summary>
public class AccountsPartTests
{
    /// <summary>The accounts read their own section of the host's configuration, as they are named.</summary>
    [Test]
    public void TheAccounts_ReadTheirOwnSection()
    {
        var agent = new LouisAgentBuilder(new ServiceCollection(), new ConfigurationBuilder()
            .AddInMemoryCollection([KeyValuePair.Create<string, string?>("Accounts:CookieDomain", ".example.test")])
            .Build());

        agent.Accounts();

        var options = agent.Services.Select(service => service.ImplementationInstance).OfType<AccountsOptions>();
        Assert.That(options.Single().CookieDomain, Is.EqualTo(".example.test"));
    }

    /// <summary>The accounts' two parts: their middleware before the key, and their routes.</summary>
    [Test]
    public void TheAccounts_AreKnownBeforeTheKey_AndMapTheirRoutesWithTheRest()
    {
        var app = HostWith(agent => agent.Accounts());

        var stages = app.Services.GetServices<HostPart>().Select(part => part.Stage);

        Assert.That(stages, Is.EqualTo(new[] { HostStage.WhoYouAre, HostStage.Routes }));
    }

    /// <summary>A host with the accounts and no database comes up, and maps no account route.</summary>
    [Test]
    public async Task WithNoDatabase_TheHostRuns_AndHasNoAccountRoute()
    {
        await using var app = HostWith(agent => agent.Accounts());

        app.UseLouisAgent();
        await app.StartAsync();
        var answer = await app.GetTestClient().GetAsync("/account/manage/info");

        Assert.That((int)answer.StatusCode, Is.EqualTo(404));
    }

    /// <summary>The accounts' section is recorded with its options type.</summary>
    [Test]
    public void TheAccountsSection_IsRecorded()
    {
        var agent = new LouisAgentBuilder();

        agent.Accounts();

        Assert.That(Sections.BoundIn(agent.Services),
            Is.EqualTo(new[] { new BoundSection(AccountsOptions.Section, typeof(AccountsOptions)) }));
    }

    /// <summary>A web host on the builder, on a test server.</summary>
    private static WebApplication HostWith(Action<LouisAgentBuilder> parts)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.AddLouisAgent(parts);
        return builder.Build();
    }
}
