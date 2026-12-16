namespace LouisAgent.Api.Sessions.Store.Mongo;

/// <summary>
/// The exception a tool result that failed carries once it is read back from a saved turn: the saved turn keeps that
/// the result failed, and its message is the result's own text, never the original exception's type, message or stack.
/// </summary>
internal sealed class ToolFailedException(string message) : Exception(message);
