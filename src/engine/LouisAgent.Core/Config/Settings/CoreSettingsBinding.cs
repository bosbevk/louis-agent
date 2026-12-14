using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Settings.Agent;
using LouisAgent.Core.Config.Settings.Limits;
using LouisAgent.Core.Config.Settings.Llm;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Config.Settings;

/// <summary>
/// Core's settings bound from a host's configuration, each section into its options, worked out and checked: the one
/// registration a host's builder makes, and the same, read at once, for a host built by hand.
/// </summary>
/// <remarks>
/// Microsoft's options pattern, registered in one place so every host binds the same way, and a host built by hand
/// reads its settings through the same registration rather than a second copy of it, so the two can't drift.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options">Options pattern in .NET</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0139-a-hosts-settings-are-options-appsettings-their-defaults.md">ADR 0139: a host's settings are options, appsettings their defaults</seealso>
public static class CoreSettingsBinding
{
    /// <summary>The section core's own settings are read from.</summary>
    public const string AgentSection = "Agent";

    /// <summary>The section the models' settings are read from.</summary>
    public const string LlmSection = "Llm";

    /// <summary>The section the limits a host may tune are read from.</summary>
    public const string LimitsSection = "Limits";

    /// <summary>
    /// Core's settings from this configuration, through the same registration a host's builder makes; a value that
    /// can't be right throws, naming its key.
    /// </summary>
    public static CoreSettings From(IConfiguration configuration)
    {
        var services = new ServiceCollection();
        services.AddSingleton(configuration);
        Add(services);
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<CoreSettings>();
    }

    /// <summary>
    /// Binds core's settings from the host's configuration, worked out and checked at start, as one value and the
    /// agent's own by type.
    /// </summary>
    public static void Add(IServiceCollection services)
    {
        SettingsSection.Bind<AgentOptions, AgentOptionsChecks>(services, AgentSection);
        services.AddSingleton<IPostConfigureOptions<AgentOptions>, AgentOptionsDefaults>();

        SettingsSection.Bind<LlmSettings, LlmSettingsChecks>(services, LlmSection);
        services.AddSingleton<IConfigureOptions<LlmSettings>>(provider =>
            new LlmProfilesBinder(provider.GetRequiredService<IConfiguration>()));
        services.AddSingleton<IPostConfigureOptions<LlmSettings>, LlmSettingsDefaults>();

        SettingsSection.Bind<EngineLimits, EngineLimitsValidator>(services, LimitsSection);

        // The host is handed them as one value, read when it is first asked for.
        services.AddSingleton(provider => new CoreSettings(
            provider.GetRequiredService<IOptions<AgentOptions>>().Value,
            provider.GetRequiredService<IOptions<LlmSettings>>().Value,
            provider.GetRequiredService<IOptions<EngineLimits>>().Value));
        // The agent's own settings by type too, for a part that asks only for them.
        services.AddSingleton(provider => provider.GetRequiredService<CoreSettings>().Agent);
    }
}
