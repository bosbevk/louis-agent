using LouisAgent.Abstractions.Messages;
using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Messages;
using LouisAgent.Api.Config;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Accounts.Hosting;

/// <summary>
/// The accounts as a part of a web host: their services, their middleware in the who-you-are stage, so a signed-in
/// person is known before the key check reads them, and their routes under <c>/account</c> in the routes stage. With
/// no database set they log that there are none and add nothing.
/// </summary>
/// <remarks>
/// A bridge between the accounts, which reference no engine, and the API, whose stages they run in: the accounts
/// referencing the API would carry the engine into them, and the API referencing the accounts would carry EF Core
/// and SQL Server into every host. It is added through the builder's <c>Services</c>, as every part is.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class AccountsPart
{
    /// <summary>Takes the framework's accounts, on the database their section of the configuration names.</summary>
    public static LouisAgentBuilder Accounts(this LouisAgentBuilder agent)
    {
        // Checked as the host starts, as every part's settings are, and read now as well, since without a database
        // no account service is registered at all.
        SettingsSection.Bind<AccountsOptions, AccountsOptionsChecks>(agent.Services, AccountsOptions.Section);
        agent.Services.AddAccounts(AccountsOptions.From(agent.Configuration));
        agent.Services.AddSingleton(new HostPart(HostStage.WhoYouAre, UseAccounts));
        agent.Services.AddSingleton(new HostPart(HostStage.Routes, stage => stage.App.MapLouisAgentAccounts()));
        return agent;
    }

    /// <summary>
    /// The accounts' middleware, refused first where the API's door for visitors is open beside them, or where the
    /// sign-in keys' folder lies in the agent's workspace. Both are asked here, the one place that knows both sides.
    /// </summary>
    private static void UseAccounts(HostStageContext stage)
    {
        var services = stage.App.Services;
        var accounts = services.GetRequiredService<AccountsOptions>();
        var agent = services.GetRequiredService<AgentOptions>();
        if (accounts.Enabled && services.GetService<OpenDoorOptions>() is { Identities.Count: > 0 })
            throw new InvalidOperationException(MessageText.Format(AccountErrorMessage.AccountsWithTheDoor));
        if (accounts is { Enabled: true, SignInKeysDirectory: { } keysFolder })
            SignInKeysWorkspaceGuard.Check(keysFolder, agent.WorkspaceRoot);

        // The sign-in keys are checked against the user the agent's own settings run its programs as.
        stage.App.UseLouisAgentAccounts(agent.Scripts.Account);
    }
}
