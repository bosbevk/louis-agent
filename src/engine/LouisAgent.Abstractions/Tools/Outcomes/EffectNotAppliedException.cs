namespace LouisAgent.Abstractions.Tools.Outcomes;

/// <summary>
/// What a tool throws when it stopped before doing anything that could change the world, so the audit records its
/// call as failed rather than unknown. A tool throws it only from a point where nothing was done yet.
/// </summary>
/// <param name="message">What the model is told, as with any failure: why nothing was done, and what to do.</param>
/// <param name="inner">The failure that stopped it, when there was one.</param>
public sealed class EffectNotAppliedException(string message, Exception? inner = null) : Exception(message, inner);
