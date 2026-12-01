namespace LouisAgent.Core.Sessions.Messages.Holes;

/// <summary>A web replay setting no mode has: the value given, and the modes there are.</summary>
public sealed record UnknownWebReplayHoles(string? Value, string Supported);
