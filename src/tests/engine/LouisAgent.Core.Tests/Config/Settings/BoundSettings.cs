using LouisAgent.Core.Config;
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
        CoreSettings.AgentFrom(new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Where(s => s.Value is not null).Select(s =>
                KeyValuePair.Create($"{CoreSettings.AgentSection}:{s.Key}", s.Value)))
            .Build());
}
