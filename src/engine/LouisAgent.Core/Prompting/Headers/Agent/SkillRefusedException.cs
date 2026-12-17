namespace LouisAgent.Core.Prompting.Headers.Agent;

/// <summary>
/// A skill can't be read, or its owner can't be asked: the message names the skill or the reason, and what to change.
/// </summary>
public sealed class SkillRefusedException(string message) : Exception(message)
{
    /// <summary>
    /// Whether what was asked may have been done all the same, as when the owner was reached and its answer never came.
    /// </summary>
    public bool OutcomeUnknown { get; init; }
}
