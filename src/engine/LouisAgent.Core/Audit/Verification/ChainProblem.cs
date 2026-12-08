namespace LouisAgent.Core.Audit.Verification;

/// <summary>Why the audit record stops being one chain at a line.</summary>
public enum ChainProblem
{
    /// <summary>The line isn't a whole, untouched envelope: changed, cut, or not one at all.</summary>
    LineUnreadable,

    /// <summary>The line's sequence isn't the one after the line before: a line is missing, or out of order.</summary>
    SequenceNotNext,

    /// <summary>The line doesn't name the hash of the line before: that line was written again.</summary>
    PreviousNotTheLineBefore,

    /// <summary>
    /// The line doesn't name exactly the torn bytes before it, since the last whole line: one is left out, named
    /// wrong, or isn't there.
    /// </summary>
    TornNotNamed,

    /// <summary>
    /// The line's envelope is whole and chained, but the record inside it isn't one this build reads: a kind no writer
    /// writes, or a field missing or wrong.
    /// </summary>
    RecordUnreadable,
}
