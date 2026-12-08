namespace LouisAgent.Core.Audit.Records;

/// <summary>
/// Where a call's effect in the record came from: its tool's own declaration, or the worst case assumed.
/// </summary>
public enum EffectSource
{
    /// <summary>The tool's method declared it.</summary>
    Declared,

    /// <summary>
    /// Nothing declared it, as for a function no method of ours made, so the worst case is recorded: destructive and
    /// open-world.
    /// </summary>
    Assumed
}
