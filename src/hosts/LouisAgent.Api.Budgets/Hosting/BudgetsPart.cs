using LouisAgent.Api.Config;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Budgets.Hosting;

/// <summary>
/// The budgets as a part of a web host (F140.2): what the agents may spend, kept where the chats are, the check every
/// turn asks, and their routes on the API's group, the admin's behind the admin key the API read.
/// </summary>
/// <remarks>
/// A part a library adds through the builder's <c>Services</c>, Louis's pick of 2026-11-30. It takes the admin key
/// from the API's part, so it reads no setting of the API's itself.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class BudgetsPart
{
    /// <summary>Takes the budgets: the visitors' and each visitor's, and a chat that asks to go on.</summary>
    public static LouisAgentBuilder Budgets(this LouisAgentBuilder agent)
    {
        agent.Services.AddBudgets();
        agent.Services.AddSingleton(new HostPart(HostStage.Routes, MapRoutes));
        return agent;
    }

    /// <summary>The budgets' routes on the API's group, the admin's behind the admin key the API read.</summary>
    private static void MapRoutes(HostStageContext stage) =>
        stage.Group.MapLouisAgentBudgets(stage.App.Services.GetRequiredService<AdminOptions>().AdminKey);
}
