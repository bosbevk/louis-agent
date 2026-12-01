using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Acp.Rider;

/// <summary>Rider's tools as a part of the host: <c>agent.RiderTools()</c> on the builder.</summary>
public static class RiderToolsPart
{
    /// <summary>
    /// Names Rider's tool discovery, on the host's <c>Acp:Rider</c> settings, read as the host is composed since the
    /// discovery is named as itself.
    /// </summary>
    public static LouisAgentBuilder RiderTools(this LouisAgentBuilder agent)
    {
        agent.Services.AddSingleton(new BoundSection(RiderOptions.Section, typeof(RiderOptions)));
        return agent.Discovery(new RiderToolDiscovery(RiderOptions.From(agent.Configuration)));
    }
}
