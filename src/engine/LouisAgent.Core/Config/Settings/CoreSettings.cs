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
public static class CoreSettings
{
    /// <summary>The section core's own settings are read from.</summary>
    public const string AgentSection = "Agent";

    /// <summary>Binds core's settings from the host's configuration, worked out and checked at start.</summary>
    public static void Add(IServiceCollection services)
    {
        services.AddOptionsWithValidateOnStart<AgentOptions>().BindConfiguration(AgentSection);
        services.AddSingleton<IPostConfigureOptions<AgentOptions>, AgentOptionsDefaults>();
        services.AddSingleton<IValidateOptions<AgentOptions>, AgentOptionsValidator>();
        services.AddSingleton<IValidateOptions<AgentOptions>, AgentOptionsChecks>();
    }

    /// <summary>
    /// Core's settings from this configuration, through the same registration a host's builder makes; a value that
    /// can't be right throws, naming its key.
    /// </summary>
    public static AgentOptions AgentFrom(IConfiguration configuration)
    {
        var services = new ServiceCollection();
        services.AddSingleton(configuration);
        Add(services);
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<AgentOptions>>().Value;
    }
}
