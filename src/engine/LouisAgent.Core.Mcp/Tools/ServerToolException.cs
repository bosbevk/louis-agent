namespace LouisAgent.Core.Mcp.Tools;

/// <summary>
/// A server's tool that was called and gave no good answer: it said that it failed, or nothing came back and nobody
/// knows whether it ran. Its message is what the model reads, so it never holds the server's address.
/// </summary>
/// <param name="message">What the model is told.</param>
/// <param name="why">The failure under it, when there was one.</param>
internal sealed class ServerToolException(string message, Exception? why = null) : Exception(message, why);
