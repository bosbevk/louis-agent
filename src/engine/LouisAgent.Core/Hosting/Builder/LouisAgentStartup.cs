using LouisAgent.Core.Logging;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Hosting.Builder;

/// <summary>
/// The one call every host's program makes (F140): <c>builder.AddLouisAgent(agent => …)</c> on .NET's host builder,
/// the same for a web host and a console host.
/// </summary>
/// <remarks>
/// An extension on .NET's <see cref="IHostApplicationBuilder"/>, Louis's pick (2026-11-29: "IHostApplicationBuilder
/// everywhere") over a builder in core with a web layer beside it and over <c>IServiceCollection</c>: one method
/// for every kind of host, on the builder Microsoft recommends for new projects.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/en-us/dotnet/core/extensions/generic-host">.NET generic host</seealso>
public static class LouisAgentStartup
{
    /// <summary>
    /// Names the host's parts and its catalogue in <paramref name="build"/>, and adds them to the host.
    /// </summary>
    public static IHostApplicationBuilder AddLouisAgent(this IHostApplicationBuilder builder,
        Action<LouisAgentBuilder> build)
    {
        var agent = new LouisAgentBuilder();
        build(agent);

        // The host's own console logger writes to stdout, the ACP and MCP servers' protocol, so the host logs through
        // core's logger instead, which writes to stderr (ADR 0009).
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(AgentLogging.HostProvider());
        return builder;
    }
}
