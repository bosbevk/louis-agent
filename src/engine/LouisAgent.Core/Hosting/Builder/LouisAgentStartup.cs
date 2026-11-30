using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting.EnvFiles;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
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
/// for every kind of host, on the builder Microsoft recommends for new projects. It owns the host's logging (Louis's
/// pick C3 of #604's review): a provider added before it is removed with the host's own, core's is put in their place,
/// and a provider added after it stays, so a program adds its own after this call.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
/// <seealso href="https://learn.microsoft.com/en-us/dotnet/core/extensions/generic-host">.NET generic host</seealso>
public static class LouisAgentStartup
{
    /// <summary>
    /// Names the host's parts and its catalogue in <paramref name="build"/>, and adds them to the host. A host calls it
    /// once: a second call registers everything again, and the last one wins.
    /// </summary>
    public static IHostApplicationBuilder AddLouisAgent(this IHostApplicationBuilder builder,
        Action<LouisAgentBuilder> build) =>
        AddLouisAgent(builder, build, (catalog, services) => AgentHost.Build(catalog, services));

    /// <summary>
    /// The same, with the function that builds the host's context, so a test can hold that it is called once, late,
    /// with the builder's own parts.
    /// </summary>
    internal static IHostApplicationBuilder AddLouisAgent(this IHostApplicationBuilder builder,
        Action<LouisAgentBuilder> build, Func<AgentCatalog, HostServices, AgentHostContext> buildContext)
    {
        // The .env files first, so a pack the program builds in the lambda with its settings reads them; then the
        // host's configuration reloaded in place, so it sees them too and its providers keep their order and
        // precedence (Louis's pick C1 of #604's review). AgentHost.Build loads them again for a host built by hand,
        // which changes nothing, since a loaded value is never overwritten.
        HostEnvironment.Load();
        (builder.Configuration as IConfigurationRoot)?.Reload();

        // Every part registers straight on the host's services as the lambda names it.
        var agent = new LouisAgentBuilder(builder.Services);
        build(agent);

        // The catalogue is built now, so one that breaks a rule stops the program before anything runs.
        var catalog = agent.BuildCatalog();
        var services = agent.BuildServices();
        builder.Services.AddSingleton(catalog);
        builder.Services.AddSingleton(services);

        // The context is built the first time it is asked for, so a host that never wants a model, as the MCP server's
        // tool host, asks only for the catalogue and the services.
        builder.Services.AddSingleton(_ => buildContext(catalog, services));

        // The host's own console logger writes to stdout, the ACP and MCP servers' protocol, so the host logs through
        // core's logger instead, which writes to stderr (ADR 0009).
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(AgentLogging.CreateHostProvider());
        return builder;
    }
}
