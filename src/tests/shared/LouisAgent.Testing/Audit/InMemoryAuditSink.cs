using System.Collections.Concurrent;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Hosting;

namespace LouisAgent.Testing.Audit;

/// <summary>
/// An audit sink that keeps its records in memory, calls and decisions, always ready, so an engine a test builds runs
/// its tools with the audit on, as every host's engine does. One is shared by the tests that only need the audit on.
/// </summary>
public sealed class InMemoryAuditSink : IAuditSink
{
    private readonly ConcurrentQueue<AuditEvent> _records = new();

    /// <summary>The one the tests share when they don't read what it holds.</summary>
    public static InMemoryAuditSink Shared { get; } = new();

    /// <summary>What a test's host is handed when it needs nothing but the audit on: the shared sink.</summary>
    public static HostServices Services { get; } = new(Audit: Shared);

    /// <summary>Every tool call's record written, in the order it was written.</summary>
    public IReadOnlyList<AuditEvent.ToolCall> Records => [.. _records.OfType<AuditEvent.ToolCall>()];

    /// <summary>Every decision's record written, in the order it was written.</summary>
    public IReadOnlyList<AuditEvent.Decision> Decisions => [.. _records.OfType<AuditEvent.Decision>()];

    /// <summary>Always ready.</summary>
    public void EnsureReady()
    {
    }

    /// <summary>Nothing to open: no other writer shares its memory, and it states no claim.</summary>
    public Task<int> OpenAsync(CancellationToken cancellationToken) => Task.FromResult(0);

    /// <summary>Keeps the record.</summary>
    public Task WriteAsync(AuditEvent record, CancellationToken cancellationToken)
    {
        _records.Enqueue(record);
        return Task.CompletedTask;
    }
}
