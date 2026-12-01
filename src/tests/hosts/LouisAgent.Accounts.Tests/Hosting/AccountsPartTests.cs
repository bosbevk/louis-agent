using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Hosting;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Testing.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Accounts.Tests.Hosting;

/// <summary>
/// F140.2: the accounts as a part of the builder's host. Their middleware sits in the who-you-are stage, so a
/// signed-in person is known before the key check, whatever order a program names the parts in, and their routes in
/// the routes stage; with no database the host still comes up, with no account route.
/// </summary>
public class AccountsPartTests
{
    /// <summary>The accounts with no database, as a host without one has them.</summary>
    private static readonly AccountsOptions NoDatabase = new(null, AccountsOptions.DefaultTenantId, null);

    /// <summary>The accounts' two parts: their middleware before the key, and their routes.</summary>
    [Test]
    public void TheAccounts_AreKnownBeforeTheKey_AndMapTheirRoutesWithTheRest()
    {
        var app = HostWith(agent => agent.Accounts(NoDatabase));

        var stages = app.Services.GetServices<HostPart>().Select(part => part.Stage);

        Assert.That(stages, Is.EqualTo(new[] { HostStage.WhoYouAre, HostStage.Routes }));
    }

    /// <summary>A host with the accounts and no database comes up, and maps no account route.</summary>
    [Test]
    public async Task WithNoDatabase_TheHostRuns_AndHasNoAccountRoute()
    {
        await using var app = HostWith(agent => agent.Accounts(NoDatabase));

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

        agent.Accounts(NoDatabase);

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
