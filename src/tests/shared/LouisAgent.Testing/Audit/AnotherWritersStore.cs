using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Sinks;

namespace LouisAgent.Testing.Audit;

/// <summary>
/// A store of a place whose lines name another writer, as that writer's own process would have appended them: the
/// lines go in through the place's own store, at its end, so they chain as any other line does.
/// </summary>
/// <remarks>Decorator: everything but the writer is the store's own.</remarks>
public sealed class AnotherWritersStore(IAuditStore store, string writer) : IAuditStore
{
    /// <inheritdoc />
    public string Where => store.Where;

    /// <summary>The other writer, whom every line this store appends names.</summary>
    public string Writer => writer;

    /// <inheritdoc />
    public AuditGuarantee Guarantee => store.Guarantee;

    /// <summary>Appends a record at the place's end through its store, as that other writer.</summary>
    public static Task PlaceAsync(IAuditStore store, string writer, AuditEvent record) =>
        new ChainedAuditSink(new AnotherWritersStore(store, writer)).WriteAsync(record, CancellationToken.None);

    /// <inheritdoc />
    public Task AppendAsync(Func<ChainTip, AuditLine> lineAfter, CancellationToken cancellationToken) =>
        store.AppendAsync(lineAfter, cancellationToken);

    /// <inheritdoc />
    public Task<int> OpenAsync(Func<AuditEvent, ChainTip, AuditLine> lineOf, CancellationToken cancellationToken) =>
        store.OpenAsync(lineOf, cancellationToken);
}
