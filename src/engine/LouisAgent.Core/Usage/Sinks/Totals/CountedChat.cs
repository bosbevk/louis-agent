using LouisAgent.Core.Usage.Records;

namespace LouisAgent.Core.Usage.Sinks.Totals;

/// <summary>Whose spending a chat's is, as its latest ledger line says: the names its totals are kept by.</summary>
/// <param name="Session">The chat itself; none for a request made outside one.</param>
/// <param name="AskedBy">The chat whose turn asked for this one; none when no one did.</param>
/// <param name="Run">The run it works for, if any.</param>
/// <param name="Task">The task it works for, if any.</param>
/// <param name="Service">The service it works for, if any.</param>
/// <param name="Visitor">The visitor's tag for the day, if one is behind it.</param>
/// <param name="LastLine">The UTC day of that line.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
internal sealed record CountedChat(
    string? Session,
    string? AskedBy,
    string? Run,
    string? Task,
    string? Service,
    string? Visitor,
    DateOnly LastLine)
{
    /// <summary>The names on one line of the ledger.</summary>
    public static CountedChat Of(UsageRecord line) =>
        new(line.Session, line.AskedBy, line.Run, line.Task, line.Service, line.Visitor,
            DateOnly.FromDateTime(line.At.UtcDateTime));
}
