namespace LouisAgent.Abstractions.Web.Messages.Holes.Google;

/// <summary>What Google said when its quota ran out.</summary>
public sealed record GoogleQuotaExceededHoles(string Detail);
