using LouisAgent.Acp.Config;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;

namespace LouisAgent.Acp;

/// <summary>
/// The ACP server as a part of the host: its settings, the host's <c>Acp</c> section, and its limits,
/// <c>Acp:Limits</c>, bound and checked, which <see cref="AcpHost.RunAcpAsync"/> serves Rider with.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class AcpPart
{
    /// <summary>
    /// Takes the ACP server's settings and limits from the configuration; a limit out of range stops the start.
    /// </summary>
    public static LouisAgentBuilder Acp(this LouisAgentBuilder agent)
    {
        SettingsSection.Bind<AcpSettings>(agent.Services, AcpSettings.Section);
        SettingsSection.Bind<AcpLimits, AcpLimitsValidator>(agent.Services, AcpLimits.Section);
        return agent;
    }
}
