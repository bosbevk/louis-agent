namespace LouisAgent.Core.Hosting.SessionLlms;

/// <summary>
/// A chat named a model profile or a pair this host doesn't have, or a lookup agent was given one, so it is refused or
/// the host doesn't start.
/// </summary>
public sealed class SessionLlmException(string message) : Exception(message);
