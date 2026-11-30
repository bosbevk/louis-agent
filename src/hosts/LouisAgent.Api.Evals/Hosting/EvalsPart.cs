using LouisAgent.Api.Config;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Evals.Hosting;

/// <summary>
/// The evals of the host's agents as a part of a web host (F140.2): their settings read once, their services with
/// the judge on the host's provider and its ledger, and their routes on the API's group, behind the admin key the API
/// read.
/// </summary>
/// <remarks>
/// A part a library adds through the builder's <c>Services</c>, Louis's pick of 2026-11-30. It takes the admin key
/// from the API's part, so it reads no setting of the API's itself.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0134-an-eval-is-one-file-of-conversations.md">ADR 0134: an eval is one file of conversations</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class EvalsPart
{
    /// <summary>Takes the evals of the host's agents: read at start-up, run one at a time in the background.</summary>
    public static LouisAgentBuilder Evals(this LouisAgentBuilder agent)
    {
        var options = EvalsOptions.FromEnvironment();
        agent.Services.AddEvals(provider => Judge(provider, options), options);
        agent.Services.AddSingleton(new HostPart(HostStage.Routes, MapRoutes));
        return agent;
    }

    /// <summary>The judge's client, on the host's provider and its ledger.</summary>
    private static IChatClient Judge(IServiceProvider provider, EvalsOptions options) =>
        EvalsStartup.JudgeClient(provider.GetRequiredService<AgentHostContext>(),
            provider.GetRequiredService<HostServices>().ClientFactory(), options);

    /// <summary>The evals' routes on the API's group, behind the admin key the API read.</summary>
    private static void MapRoutes(HostStageContext stage) =>
        stage.Group.MapLouisAgentEvals(stage.App.Services.GetRequiredService<AdminOptions>().AdminKey);
}
