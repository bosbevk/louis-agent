using LouisAgent.Api.Messages;
using LouisAgent.Composition.Messages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Hosting;

/// <summary>
/// Runs a web host's parts once it is built (F140): every <see cref="HostPart"/> the builder's parts registered, stage
/// by stage in <see cref="HostStage"/>'s order, and within a stage in the order they were registered. So a program
/// writes no order of its own, and the accounts come before the key whatever order they were named in.
/// </summary>
/// <remarks>
/// Louis's constraints, 2026-11-30: the stages run in their fixed order, the order of registration within a stage is
/// kept, and nothing here changes the services, which ASP.NET has built by now. The container keeps its registrations
/// in order, which is the order a part was named in the builder's lambda.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class HostStages
{
    /// <summary>
    /// Runs the host's parts in their stages. A host whose program named no part is refused, saying what to call.
    /// </summary>
    public static WebApplication UseLouisAgent(this WebApplication app)
    {
        var parts = app.Services.GetServices<HostPart>().ToList();
        if (parts.Count == 0) throw new InvalidOperationException(MessageText.Format(ApiLogMessage.NoHostParts));

        // The API's group, made once, by the first routes part that asks, after the key stage has run.
        var group = new Lazy<RouteGroupBuilder>(app.MapLouisAgentHostGroup);
        foreach (var stage in Enum.GetValues<HostStage>())
        {
            var inStage = parts.Where(part => part.Stage == stage).ToList();
            if (inStage.Count == 0) continue;

            var context = new HostStageContext(app, stage == HostStage.Routes ? group : null);
            foreach (var part in inStage) part.Use(context);
        }

        return app;
    }
}
