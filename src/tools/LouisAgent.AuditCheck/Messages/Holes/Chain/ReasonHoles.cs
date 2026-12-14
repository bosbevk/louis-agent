namespace LouisAgent.AuditCheck.Messages.Holes.Chain;

/// <summary>Why a folder can't be checked, in the words core gave when it refused it.</summary>
public sealed record ReasonHoles(string Reason);
