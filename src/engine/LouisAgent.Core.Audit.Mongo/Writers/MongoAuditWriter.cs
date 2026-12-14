using System.Collections.Concurrent;
using LouisAgent.Core.Audit.Files;

namespace LouisAgent.Core.Audit.Mongo.Writers;

/// <summary>
/// This process as one writer of an audit collection: the id every line it appends names, the gate that lets one of
/// its appends in at a time, and whether its claim is written.
/// </summary>
/// <remarks>
/// Multiton, keyed by the server, database and collection, as the file store's writer is keyed by its folder: every
/// store a process opens on one collection shares it, so the process never races itself for the end, and two of its
/// sinks never look like two writers.
/// </remarks>
internal sealed class MongoAuditWriter
{
    /// <summary>Each collection's writer in this process, by the place its store names.</summary>
    private static readonly ConcurrentDictionary<string, MongoAuditWriter> Writers = new(StringComparer.Ordinal);

    /// <summary>Holds a new writer's id.</summary>
    private MongoAuditWriter(string id) => Id = id;

    /// <summary>The id every line this process appends to the collection names.</summary>
    public string Id { get; }

    /// <summary>The gate every store of the collection in this process waits at, so one append runs at once.</summary>
    public AuditGate Gate { get; } = new();

    /// <summary>
    /// Whether this writer's claim is in the collection, so the stores of it in this process state it once between
    /// them; set only once the line is in.
    /// </summary>
    public bool Claimed { get; set; }

    /// <summary>The collection's writer in this process, made with a new id the first time it is asked for.</summary>
    public static MongoAuditWriter For(string where) =>
        Writers.GetOrAdd(where, _ => new MongoAuditWriter(Guid.NewGuid().ToString("N")));
}
