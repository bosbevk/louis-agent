namespace LouisAgent.Core.Agent.Messages.Holes.Audit;

/// <summary>The request whose answer the record still can't take, and what the record said.</summary>
public sealed record LateAnswerNotRecordedHoles(string Request, string Reason);
