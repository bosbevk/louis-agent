namespace LouisAgent.Core.Web.Abstractions.Messages.Holes.Google;

/// <summary>Google's status and what it said.</summary>
public sealed record GoogleFailedHoles(int Status, string Detail);
