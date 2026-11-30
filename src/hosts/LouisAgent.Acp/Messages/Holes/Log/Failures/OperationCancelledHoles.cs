namespace LouisAgent.Acp.Messages.Holes.Log.Failures;

/// <summary>Why a turn was cancelled, in the cancellation's own words.</summary>
public sealed record OperationCancelledHoles(string Reason);
