namespace LouisAgent.SessionStream.Wire.Requests.Skills;

/// <summary>
/// The person's decision about a skill the agent made, the skill named by the route, as a <see cref="SkillDecision"/>'s
/// wire name. A body that names none, or one this API doesn't know, is refused.
/// </summary>
/// <param name="Decision">approved, this_chat_only or rejected.</param>
public sealed record SkillDecisionRequest(string? Decision)
{
    /// <summary>
    /// The hash of the version the person was shown, which an approval or a keep holds for; a rejection needs none.
    /// </summary>
    public string? Hash { get; init; }
}
