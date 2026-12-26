namespace LouisAgent.Core.Agent.Messages.Holes.Approvals;

/// <summary>The request whose answer was refused, and why, by the refusal's wire name.</summary>
public sealed record ApprovalAnswerRefusedHoles(string Request, string Refusal);
