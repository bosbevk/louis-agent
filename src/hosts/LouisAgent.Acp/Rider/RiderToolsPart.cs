using LouisAgent.Core.Hosting.Builder;

namespace LouisAgent.Acp.Rider;

/// <summary>Rider's tools as a part of the host (F140.1): <c>agent.RiderTools()</c> on the builder.</summary>
public static class RiderToolsPart
{
    /// <summary>Names Rider's tool discovery.</summary>
    public static LouisAgentBuilder RiderTools(this LouisAgentBuilder agent) =>
        agent.Discovery(RiderToolDiscovery.FromEnvironment());
}
