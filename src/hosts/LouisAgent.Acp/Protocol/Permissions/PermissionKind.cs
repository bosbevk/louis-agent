using System.Text.Json.Serialization;
using LouisAgent.Choices;

namespace LouisAgent.Acp.Protocol.Permissions;

/// <summary>
/// What a permission option does, as the protocol names it; Rider picks its icon from it, and the option's id is the
/// same name, so the reply says which was chosen.
/// </summary>
/// <seealso href="https://agentclientprotocol.com/protocol/tool-calls">ACP: tool calls, requesting permission</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
[JsonConverter(typeof(JsonStringEnumConverter<PermissionKind>))]
internal enum PermissionKind
{
    /// <summary>The call runs, this once.</summary>
    [WireName("allow_once")] AllowOnce,

    /// <summary>The call runs, and the same call with the same arguments for the rest of the chat.</summary>
    [WireName("allow_always")] AllowAlways,

    /// <summary>The call doesn't run.</summary>
    [WireName("reject_once")] RejectOnce
}
