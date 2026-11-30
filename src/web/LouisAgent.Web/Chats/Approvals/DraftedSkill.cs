using LouisAgent.SessionStream.Wire.Requests.Skills;

namespace LouisAgent.Web.Chats.Approvals;

/// <summary>
/// A skill the agent made in a turn, which no chat may use until the person decides: its name, what it does, and the
/// decision once taken. Kept with the chat, so its card still asks after a reload.
/// </summary>
public sealed class DraftedSkill
{
    /// <summary>The skill's name, which the decision names.</summary>
    public required string Name { get; init; }

    /// <summary>What the skill does, as its maker wrote it; none when it says nothing.</summary>
    public string? Description { get; init; }

    /// <summary>The person's decision: every chat, this chat only, none, or none taken yet.</summary>
    public SkillDecision? Decision { get; set; }
}
