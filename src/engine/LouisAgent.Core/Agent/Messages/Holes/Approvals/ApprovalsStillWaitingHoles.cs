namespace LouisAgent.Core.Agent.Messages.Holes.Approvals;

/// <summary>How many requests for approval still wait when a host tries to go on without their answers.</summary>
/// <param name="Outstanding">The requests with no answer yet.</param>
public sealed record ApprovalsStillWaitingHoles(int Outstanding);
