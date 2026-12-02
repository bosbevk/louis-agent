using LouisAgent.SessionStream.Wire.Requests.Skills;

namespace LouisAgent.Web.Chats.Approvals.Skills;

/// <summary>
/// A skill the agent made in a turn, which no chat may use until the person decides: its name, what it does, and the
/// decision once taken. Kept with the chat, so its card still asks after a reload.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
public sealed class DraftedSkill(string name)
{
    /// <summary>The skill's name, which the decision names.</summary>
    public string Name { get; } = name;

    /// <summary>What the skill does, as its maker wrote it; none when it says nothing.</summary>
    public string? Description { get; init; }

    /// <summary>The hash of the version announced, which the decision holds for; none when none came.</summary>
    public string? Hash { get; init; }

    /// <summary>The person's decision: every chat, this chat only, none, or none taken yet.</summary>
    public SkillDecision? Decision { get; set; }
}
