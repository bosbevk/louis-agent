using System.ComponentModel;
using LouisAgent.Choices;

namespace LouisAgent.Core.Config;

/// <summary>
/// <c>Api:Auth</c> and <c>Mcp:Auth</c>: whether a host that serves over the network may start without a key; read by
/// name, never a number, since <c>1</c> would otherwise open a host.
/// </summary>
[TypeConverter(typeof(SettingChoiceConverter<AuthMode>))]
public enum AuthMode
{
    /// <summary>The default: without a key the host refuses to start.</summary>
    Required,

    /// <summary>The host starts without a key, on purpose, and says so; a key that is set is still checked.</summary>
    Off,
}
