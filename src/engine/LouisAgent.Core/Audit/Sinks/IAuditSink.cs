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
    /// Opens the record: states this writer's claim once, and ends as unknown every effect's start whose writer is
    /// gone, saying how many. It fails, writing nothing, when it can't tell whether a writer lives.
    /// </summary>
    Task<int> OpenAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Writes the record as the next line, and returns once it is flushed; throws
    /// <see cref="AuditUnavailableException"/> when it can't be.
    /// </summary>
    Task WriteAsync(AuditEvent record, CancellationToken cancellationToken);
}
