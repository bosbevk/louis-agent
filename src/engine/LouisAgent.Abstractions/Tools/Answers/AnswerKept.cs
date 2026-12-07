namespace LouisAgent.Abstractions.Tools.Answers;

/// <summary>What the person reads of an answer said beside its call: both, or one when it was said twice.</summary>
public enum AnswerKept
{
    /// <summary>The text and the call's answer, the text first: each says something the other doesn't.</summary>
    Both,

    /// <summary>The text alone: it says all the call's answer does, and more.</summary>
    Text,

    /// <summary>The call's answer alone: the text said it again, or there was none.</summary>
    Carried
}
