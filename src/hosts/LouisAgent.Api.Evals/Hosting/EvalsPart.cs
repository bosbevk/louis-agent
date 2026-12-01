using LouisAgent.Api.Config;
using LouisAgent.Api.Evals.Config;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LouisAgent.Api.Evals.Hosting;

/// <summary>
/// The evals of the host's agents as a part of a web host: their settings read once, their services with the judge
/// on the host's provider and its ledger, and their routes on the API's group, behind the API's admin key.
/// </summary>
/// <remarks>
/// A part a library adds through the builder's <c>Services</c>. It takes the admin key from the API's settings, so it
/// reads no setting of the API's itself.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0134-an-eval-is-one-file-of-conversations.md">ADR 0134: an eval is one file of conversations</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class EvalsPart
{
    /// <summary>Takes the evals of the host's agents: read at start-up, run one at a time in the background.</summary>
    public static LouisAgentBuilder Evals(this LouisAgentBuilder agent)
    {
        // Their settings, the host's Evals section, checked as the host starts.
        agent.Services.AddSingleton(new BoundSection(EvalsOptions.Section, typeof(EvalsOptions)));
        agent.Services.AddOptionsWithValidateOnStart<EvalsOptions>().BindConfiguration(EvalsOptions.Section);
        agent.Services.AddSingleton<IValidateOptions<EvalsOptions>, EvalsOptionsValidator>();
        agent.Services.AddSingleton(provider => provider.GetRequiredService<IOptions<EvalsOptions>>().Value);

        agent.Services.AddEvals(Judge);
        agent.Services.AddSingleton(new HostPart(HostStage.Routes, MapRoutes));
        return agent;
    }

    /// <summary>The judge's client, on the host's provider and its ledger.</summary>
    private static IChatClient Judge(IServiceProvider provider) =>
        EvalsStartup.JudgeClient(provider.GetRequiredService<AgentHostContext>(),
            provider.GetRequiredService<HostServices>().ClientFactory(), provider.GetRequiredService<EvalsOptions>());

    /// <summary>The evals' routes on the API's group, behind the admin key the API read.</summary>
    private static void MapRoutes(HostStageContext stage) =>
        stage.Group.MapLouisAgentEvals(stage.App.Services.GetRequiredService<AdminOptions>().Key);
}
