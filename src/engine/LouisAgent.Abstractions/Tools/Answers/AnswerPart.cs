namespace LouisAgent.Abstractions.Tools.Answers;

/// <summary>What one part of a turn is, for finding the text written beside the call that carries its answer.</summary>
public enum AnswerPart
{
    /// <summary>Words the model wrote, or its thinking: anything that isn't a call.</summary>
    Words,

    /// <summary>A call that went through and carries the answer the person reads.</summary>
    Carries,

    /// <summary>A call that was refused: the person saw nothing of it.</summary>
    Refused,

    /// <summary>A call that went through and did other work, such as showing a page.</summary>
    Work
}
