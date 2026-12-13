namespace LouisAgent.Core.Agent.Audit.Decisions;

/// <summary>
/// A tool's name as a decision's line keeps it: readable, or, for a made-up name without a tool name's shape, only its
/// keyed hash. One of the two is set, as an argument keeps its value and its hash apart.
/// </summary>
/// <param name="Readable">The name as it was called, when the record may keep it.</param>
/// <param name="Hash">The name's keyed hash, when it may not.</param>
internal sealed record KeptToolName(string? Readable, string? Hash);
