using LouisAgent.Accounts.Config;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Accounts.Hosting;

/// <summary>
/// The accounts as a part of a web host (F140.2): their services, their middleware in the who-you-are stage, so a
/// signed-in person is known before the key check reads them, and their routes under <c>/account</c> in the routes
/// stage. With no database set they log that there are none and add nothing.
/// </summary>
/// <remarks>
/// A bridge between the accounts, which reference no engine, and the API, whose stages they run in (Louis's pick,
/// 2026-11-30), over the accounts referencing the API, which would carry the engine into them, and over the API
/// referencing the accounts, which would carry EF Core and SQL Server into every host. It is added through the
/// builder's <c>Services</c>, as every part is.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class AccountsPart
{
    /// <summary>Takes the framework's accounts, on the database their section of the configuration names.</summary>
    public static LouisAgentBuilder Accounts(this LouisAgentBuilder agent)
    {
        // Read as they are named, since without a database no account service is registered at all.
        agent.Services.AddSingleton(new BoundSection(AccountsOptions.Section, typeof(AccountsOptions)));
        agent.Services.AddAccounts(AccountsOptions.From(agent.Configuration));
        agent.Services.AddSingleton(new HostPart(HostStage.WhoYouAre, stage => stage.App.UseLouisAgentAccounts()));
        agent.Services.AddSingleton(new HostPart(HostStage.Routes, stage => stage.App.MapLouisAgentAccounts()));
        return agent;
    }
}
