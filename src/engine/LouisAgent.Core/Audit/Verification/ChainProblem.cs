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

    /// <summary>A line with no end, with more of the record after it.</summary>
    TornInside,
}
