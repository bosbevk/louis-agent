using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Settings;
using Microsoft.Extensions.Configuration;

namespace LouisAgent.Core.Tests.Config.Settings;

/// <summary>
/// Core's settings bound from the keys a test gives, through the registration a host's builder makes.
/// </summary>
internal static class BoundSettings
{
    /// <summary>
    /// Core's settings with these keys of the <c>Agent</c> section, as
    /// <c>("HostTimeZone", "Africa/Johannesburg")</c> or <c>("RolesEnabled:0", "acme/voice-en")</c>; a key with no
    /// value is one not given, and every key not given keeps its default.
    /// </summary>
    public static AgentOptions Agent(params (string Key, string? Value)[] settings) =>
        Core(CoreSettingsBinding.AgentSection, settings).Agent;

    /// <summary>
    /// The models' settings with these keys of the <c>Llm</c> section, as <c>("Profile", "ollama")</c> or
    /// <c>("Profiles:ollama:Model", "llama3.1")</c>, given the same way.
    /// </summary>
    public static LlmSettings Llm(params (string Key, string? Value)[] settings) =>
        Core(CoreSettingsBinding.LlmSection, settings).Llm;

    /// <summary>
    /// The limits with these keys of the <c>Limits</c> section, as <c>("Turns:ToolRounds", "7")</c>, given the same
    /// way.
    /// </summary>
    public static EngineLimits Limits(params (string Key, string? Value)[] settings) =>
        Core(CoreSettingsBinding.LimitsSection, settings).Limits;

    /// <summary>Core's settings with the keys given, each under the section named.</summary>
    private static CoreSettings Core(string section, (string Key, string? Value)[] settings) =>
        CoreSettingsBinding.From(new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Where(s => s.Value is not null).Select(s =>
                KeyValuePair.Create($"{section}:{s.Key}", s.Value)))
            .Build());
}
