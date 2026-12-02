using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;

namespace LouisAgent.Acp.Rider;

/// <summary>Rider's tools as a part of the host: <c>agent.RiderTools()</c> on the builder.</summary>
public static class RiderToolsPart
{
    /// <summary>
    /// Names Rider's tool discovery, on the host's <c>Acp:Rider</c> settings, bound and checked as every part's are.
    /// </summary>
    public static LouisAgentBuilder RiderTools(this LouisAgentBuilder agent)
    {
        // Checked as the host starts, and read now as well, since the discovery is named as the host is composed.
        SettingsSection.Bind<RiderOptions, RiderOptionsValidator>(agent.Services, RiderOptions.Section);
        return agent.Discovery(new RiderToolDiscovery(RiderOptions.From(agent.Configuration)));
    }
}
