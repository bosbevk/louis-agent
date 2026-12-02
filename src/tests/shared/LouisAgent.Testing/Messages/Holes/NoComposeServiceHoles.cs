namespace LouisAgent.Testing.Messages.Holes;

/// <summary>The service a test asked for, and the compose file that has no such service.</summary>
public sealed record NoComposeServiceHoles(string Service, string File);
