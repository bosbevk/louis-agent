namespace LouisAgent.Api.Messages.Holes.Approvals;

/// <summary>How many requests still wait when the chat is asked to go on.</summary>
public sealed record ApprovalsOutstandingHoles(int Outstanding);
