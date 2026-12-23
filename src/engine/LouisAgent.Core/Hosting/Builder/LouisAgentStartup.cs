using LouisAgent.Choices;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Hosting.Builder;

/// <summary>
/// The one call every host's program makes: <c>builder.AddLouisAgent(agent => …)</c> on .NET's host builder, the
/// same for a web host and a console host.
/// </summary>
/// <remarks>
/// An extension on .NET's <see cref="IHostApplicationBuilder"/>, over a builder in core with a web layer beside it and
/// over <c>IServiceCollection</c>: one method for every kind of host, on the builder Microsoft recommends for new
/// projects. It binds core's settings from the host's configuration and checks them at start, and owns the host's
/// logging: a provider added before it is removed with the host's own, core's is put in their place, and a provider
/// added after it stays, so a program adds its own after this call.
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
        AddLouisAgent(builder, build, (catalog, services, settings) => AgentHost.Build(catalog, services, settings));

    /// <summary>
    /// The same, with the function that builds the host's context, so a test can hold that it is called once, late,
    /// with the builder's own parts and settings.
    /// </summary>
    internal static IHostApplicationBuilder AddLouisAgent(this IHostApplicationBuilder builder,
        Action<LouisAgentBuilder> build, Func<AgentCatalog, HostServices, CoreSettings, AgentHostContext> buildContext)
    {
        // Before anything is composed, since a part may log as it is.
        AgentLogging.ShowOnConsole(ReadConsoleLog(builder.Configuration));

        // Core's settings from the host's configuration, checked when the host starts.
        CoreSettingsBinding.Add(builder.Services);

        // Every part registers straight on the host's services as the lambda names it.
        var agent = new LouisAgentBuilder(builder.Services, builder.Configuration);
        build(agent);

        // The catalogue is built now, so one that breaks a rule stops the program before anything runs.
        var catalog = agent.BuildCatalog();
        var services = agent.BuildServices();
        builder.Services.AddSingleton(catalog);
        builder.Services.AddSingleton(services);

        // The context is built the first time it is asked for, so a host that never wants a model, as the MCP server's
        // tool host, asks only for the catalogue and the services.
        builder.Services.AddSingleton(provider =>
            buildContext(catalog, services, provider.GetRequiredService<CoreSettings>()));

        // The host's own console logger writes to stdout, the ACP and MCP servers' protocol, so the host logs through
        // core's logger instead, which writes to stderr (ADR 0009).
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(AgentLogging.CreateHostProvider());
        return builder;
    }

    /// <summary>
    /// What the console shows until the settings are bound: every line when the setting is missing or isn't a word it
    /// knows, which the settings' own check stops the start for.
    /// </summary>
    private static ConsoleLogMode ReadConsoleLog(IConfiguration configuration)
    {
        const string key = $"{CoreSettingsBinding.AgentSection}:{nameof(AgentOptions.ConsoleLog)}";
        SettingChoice.TryParse(configuration[key], out ConsoleLogMode? chosen);
        return chosen ?? ConsoleLogMode.All;
    }
}
