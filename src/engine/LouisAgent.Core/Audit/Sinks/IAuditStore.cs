using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;

namespace LouisAgent.Core.Audit.Sinks;

/// <summary>
/// Where the chain's lines are kept, such as a folder of monthly files. A store keeps one writer at a time at its own
/// end, by whatever means it has, and asks the sink for the line that goes after it.
/// </summary>
public interface IAuditStore
{
    /// <summary>Where it keeps the lines, as a person would find them: a folder, or a database's collection.</summary>
    string Where { get; }

    /// <summary>This writer's id, which every line it appends names, so recovery can ask whether it lives.</summary>
    string Writer { get; }

    /// <summary>What a flushed append is known to give.</summary>
    AuditGuarantee Guarantee { get; }

    /// <summary>
    /// Appends the line made after the store's own end, as durable as asked, and throws when it can't; a cancellation
    /// comes only before anything is written.
    /// </summary>
    Task AppendAsync(Func<ChainTip, AuditLine> lineAfter, AuditDurability durability,
        CancellationToken cancellationToken);

    /// <summary>
    /// In one turn of its own, finds every effect's start with no end whose writer is gone and appends, flushed, the
    /// line made of its unknown end after the store's end; says how many. It throws
    /// <see cref="AuditUnavailableException"/>, having written nothing, when it can't tell whether a writer lives.
    /// </summary>
    Task<int> RecoverAsync(Func<AuditEvent, ChainTip, AuditLine> lineOf, CancellationToken cancellationToken);
}
