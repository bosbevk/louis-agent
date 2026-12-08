namespace LouisAgent.Orchestrator.Messages.Holes.FixRequests;

/// <summary>The error whose fix was asked for already in this run.</summary>
public sealed record FixAlreadyRequestedHoles(string ErrorId);
