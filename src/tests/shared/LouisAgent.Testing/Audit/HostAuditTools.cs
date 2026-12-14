using System.ComponentModel;
using LouisAgent.Abstractions.Tools;

namespace LouisAgent.Testing.Audit;

/// <summary>
/// The tools a host's audit coverage calls: a read, a quiet effect that destroys nothing, and a destructive effect a
/// host's policy asks about. Every host proves its record on the same three calls, as a tool class or as a pack.
/// </summary>
/// <remarks>
/// Test double: each tool declares its effect and does nothing else, so a line says only what the host made of the
/// call. Their names are taken by no pack and no engine tool.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0144-auditable-tool-execution.md">ADR 0144: auditable tool execution</seealso>
public sealed class HostAuditTools
{
    /// <summary>The name of the pack and of its one toolset.</summary>
    public const string ToolsetName = "host-audit";

    /// <summary>The tools as a pack, for a host whose engine is built from a catalogue.</summary>
    public static FakePack Pack { get; } = new(ToolsetName,
        [FakePack.Toolset(ToolsetName, typeof(HostAuditTools), _ => [new HostAuditTools()])]);

    /// <summary>Looks at the desk, and changes nothing.</summary>
    [Description("Looks at the desk.")]
    [ToolEffect(ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    public string LookAtTheDesk() => "clear";

    /// <summary>Tidies the desk: it changes something, and destroys nothing.</summary>
    [Description("Tidies the desk.")]
    [ToolEffect(ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    public string TidyTheDesk() => "tidied";

    /// <summary>Clears everything off the desk, which can't be undone.</summary>
    [Description("Clears everything off the desk.")]
    [ToolEffect(ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    public string ClearTheDesk() => "cleared";
}
