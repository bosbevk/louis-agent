namespace LouisAgent.Core.Audit.Messages.Holes.Requests;

/// <summary>The request for approval whose call isn't a function's, and the type of call it is about.</summary>
public sealed record RequestNotAFunctionCallHoles(string Request, string Type);
