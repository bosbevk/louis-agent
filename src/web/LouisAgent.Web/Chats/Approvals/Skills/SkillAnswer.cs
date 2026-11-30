using LouisAgent.SessionStream.Wire.Requests.Skills;

namespace LouisAgent.Web.Chats.Approvals.Skills;

/// <summary>The person's decision about a skill the agent made, as a card's button gives it.</summary>
/// <param name="Skill">The skill decided about.</param>
/// <param name="Decision">Every chat may use it, only this one, or none.</param>
public sealed record SkillAnswer(DraftedSkill Skill, SkillDecision Decision);
