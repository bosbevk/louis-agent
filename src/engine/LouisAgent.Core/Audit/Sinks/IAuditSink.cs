using LouisAgent.Core.Audit.Records;

namespace LouisAgent.Core.Audit.Sinks;

/// <summary>
/// Where a host's audit records go. A call runs only once the sink says it can take its record, and a record that
/// can't be written throws, so no call is ever left out quietly.
/// </summary>
public interface IAuditSink
{
    /// <summary>Throws <see cref="AuditUnavailableException"/> when the sink can't take a record now.</summary>
    void EnsureReady();

    /// <summary>
    /// Writes the record as the next line, and returns once it is as durable as asked; throws
    /// <see cref="AuditUnavailableException"/> when it can't be.
    /// </summary>
    Task WriteAsync(AuditEvent record, AuditDurability durability, CancellationToken cancellationToken);
}
