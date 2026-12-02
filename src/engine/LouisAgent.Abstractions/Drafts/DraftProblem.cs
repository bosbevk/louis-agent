namespace LouisAgent.Abstractions.Drafts;

/// <summary>
/// One thing wrong with a draft the model proposed, as finished text it reads and fixes: which of the draft's fields
/// it is in, and the values that would do, where there is a known set of them.
/// </summary>
/// <remarks>
/// The smallest Notification: a check collects every problem it finds instead of stopping at the first, so the model
/// fixes them in one round. It names no kind of draft, so any check of a typed draft can hand it back.
/// </remarks>
/// <param name="Problem">What is wrong, and what to change, in words the model reads.</param>
/// <seealso href="https://martinfowler.com/articles/replaceThrowWithNotification.html">Fowler: replacing throwing exceptions with notification in validations</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
public sealed record DraftProblem(string Problem)
{
    /// <summary>The field of the draft the problem is in; none when it is the draft as a whole.</summary>
    public string? Field { get; init; }

    /// <summary>The values that would do; none when there is no known set of them.</summary>
    public IReadOnlyList<string>? ValidOptions { get; init; }
}
