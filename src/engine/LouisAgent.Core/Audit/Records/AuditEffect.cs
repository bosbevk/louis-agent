namespace LouisAgent.Core.Audit.Records;

/// <summary>
/// What a tool says it does to the world, as the audit record keeps it. A call that isn't read-only is an effect,
/// and its start is on the disk before it runs.
/// </summary>
/// <param name="ReadOnly">It only reads, and changes nothing.</param>
/// <param name="Destructive">It may change or remove what was there.</param>
/// <param name="Idempotent">Doing it twice leaves the same as doing it once.</param>
/// <param name="OpenWorld">It reaches past this machine, to a network, a device or another service.</param>
/// <param name="Source">Whether the tool declared these, or they are the worst case assumed for it.</param>
public sealed record AuditEffect(
    bool ReadOnly,
    bool Destructive,
    bool Idempotent,
    bool OpenWorld,
    EffectSource Source);
