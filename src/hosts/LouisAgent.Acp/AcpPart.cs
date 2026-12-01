using LouisAgent.Acp.Config;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LouisAgent.Acp;

/// <summary>
/// The ACP server as a part of the host: its limits, the host's <c>Acp:Limits</c> section, bound and checked, which
/// <see cref="AcpHost.RunAcpAsync"/> serves Rider with.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class AcpPart
{
    /// <summary>Takes the ACP server's limits from the configuration; one out of range stops the start.</summary>
    public static LouisAgentBuilder Acp(this LouisAgentBuilder agent)
    {
        agent.Services.AddSingleton(new BoundSection(AcpLimits.Section, typeof(AcpLimits)));
        agent.Services.AddOptionsWithValidateOnStart<AcpLimits>().BindConfiguration(AcpLimits.Section);
        agent.Services.AddSingleton<IValidateOptions<AcpLimits>, AcpLimitsValidator>();
        agent.Services.AddSingleton(provider => provider.GetRequiredService<IOptions<AcpLimits>>().Value);
        return agent;
    }
}
