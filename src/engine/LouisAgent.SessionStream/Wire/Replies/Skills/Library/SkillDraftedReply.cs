namespace LouisAgent.SessionStream.Wire.Replies.Skills.Library;

/// <summary>What the skills' owner answered to a draft: kept, proved by its example, or why not.</summary>
/// <param name="Succeeded">The draft was proved and now waits for a person's decision.</param>
/// <param name="Text">What the model reads.</param>
public sealed record SkillDraftedReply(bool Succeeded, string Text)
{
    /// <summary>
    /// Whether the draft's example was cut off, so nobody knows how far its script got; the host that asked records it.
    /// </summary>
    public bool OutcomeUnknown { get; init; }
}
