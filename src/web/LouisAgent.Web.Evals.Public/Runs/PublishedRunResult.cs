using LouisAgent.Evals.Contracts.Runs;

namespace LouisAgent.Web.Evals.Public.Runs;

/// <summary>
/// What a page got when it read the site's published run: the run and its note, or that there is none, or that it
/// couldn't be read.
/// </summary>
/// <param name="Outcome">What the read came to.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
public sealed record PublishedRunResult(PublishedRunOutcome Outcome)
{
    /// <summary>The run, when it was found.</summary>
    public EvalRun? Run { get; init; }

    /// <summary>The note beside the run, when it was found and has one.</summary>
    public PublishedRunNote? Note { get; init; }

    /// <summary>The site publishes no run.</summary>
    public static readonly PublishedRunResult NonePublished = new(PublishedRunOutcome.NonePublished);

    /// <summary>The run couldn't be fetched, or isn't a run.</summary>
    public static readonly PublishedRunResult Unreadable = new(PublishedRunOutcome.Unreadable);

    /// <summary>A run found, with its note or none.</summary>
    public static PublishedRunResult Of(EvalRun run, PublishedRunNote? note) =>
        new(PublishedRunOutcome.Found)
        {
            Run = run,
            Note = note
        };
}
