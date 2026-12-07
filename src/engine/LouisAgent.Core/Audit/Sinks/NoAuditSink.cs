using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Messages;
using LouisAgent.Core.Audit.Records;

namespace LouisAgent.Core.Audit.Sinks;

/// <summary>
/// The sink that keeps no record. It is never ready and takes no record, so an engine given it runs no tool, a read
/// or an effect, rather than run with nothing recording it.
/// </summary>
/// <remarks>
/// Null Object (Woolf, in Pattern Languages of Program Design 3): the engine always holds a sink and asks it the same
/// way, so there is no null to forget to check, and the one that holds no record refuses every call instead of
/// letting it through.
/// </remarks>
/// <seealso href="https://refactoring.guru/introduce-null-object">Refactoring.Guru: Introduce Null Object</seealso>
public sealed class NoAuditSink : IAuditSink
{
    private NoAuditSink()
    {
    }

    /// <summary>The one there is: it holds nothing, so every engine can share it.</summary>
    public static NoAuditSink Instance { get; } = new();

    /// <summary>Always refuses, since there is nowhere for a record to go.</summary>
    public void EnsureReady() => throw Refused();

    /// <summary>Nothing to recover: no record was ever written.</summary>
    public Task<int> RecoverAsync(CancellationToken cancellationToken) => Task.FromResult(0);

    /// <summary>Refuses every record.</summary>
    public Task WriteAsync(AuditEvent record, AuditDurability durability, CancellationToken cancellationToken) =>
        Task.FromException(Refused());

    // The one refusal, which names why no tool runs.
    private static AuditUnavailableException Refused() =>
        new(MessageText.Format(AuditErrorMessage.NoSink));
}
