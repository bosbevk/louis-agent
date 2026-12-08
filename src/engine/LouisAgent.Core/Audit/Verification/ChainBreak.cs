using LouisAgent.Core.Audit.Integrity.Reading;

namespace LouisAgent.Core.Audit.Verification;

/// <summary>The first place the audit record stops being one chain, named so a person can open it there.</summary>
/// <param name="File">The month's file, by its name in the audit folder.</param>
/// <param name="Line">The line in that file, counted from 1.</param>
/// <param name="Sequence">The sequence the chain was due to carry on with there.</param>
/// <param name="Problem">What is wrong at that line.</param>
/// <param name="Envelope">Why the line doesn't read, when that is the problem.</param>
public sealed record ChainBreak(string File, int Line, long Sequence, ChainProblem Problem, EnvelopeProblem? Envelope)
{
    /// <summary>Why the record inside the line doesn't read, in the reader's words, when that is the problem.</summary>
    public string? Reason { get; init; }
}
