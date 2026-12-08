namespace LouisAgent.Core.Audit.Sinks;

/// <summary>The audit record can't take a record now, so the call it was for must not run.</summary>
public sealed class AuditUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
