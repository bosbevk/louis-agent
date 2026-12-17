namespace LouisAgent.Abstractions.Packs.Toolsets;

/// <summary>
/// What a toolset says about itself beyond the settings it lacks: the words a person reads, and whether the toolset is
/// off because of it. A reason that isn't off is a note on a toolset that still loads.
/// </summary>
/// <param name="Words">What to tell a person, with none of the toolset's own address or secrets.</param>
/// <param name="IsOff">True when the toolset can't be loaded now.</param>
public sealed record ToolsetReason(string Words, bool IsOff);
