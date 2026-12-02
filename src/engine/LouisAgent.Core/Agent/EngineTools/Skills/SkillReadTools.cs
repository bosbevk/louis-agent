using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent.EngineTools.Skills.Messages;
using LouisAgent.Core.Agent.EngineTools.Skills.Messages.Holes;
using LouisAgent.Core.Messages;
using LouisAgent.Core.Prompting.Headers;
using LouisAgent.Core.Prompting.Headers.Identities;

namespace LouisAgent.Core.Agent.EngineTools.Skills;

/// <summary>
/// Hands the model one of its identity's on-demand skills, by the name its prompt lists. A session only has
/// this when its identity has such a skill, and only that identity's, so it can't read another identity's skills.
/// </summary>
/// <remarks>
/// Progressive disclosure: the prompt carries each skill's name and the line that says when it's needed, and this
/// tool is the step that fetches the rest just in time, as Anthropic's Agent Skills are read.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0114-an-identitys-skills-load-always-or-on-demand.md">ADR 0114: an identity's skills load always or on demand</seealso>
public sealed class SkillReadTools(IEnumerable<IdentitySkill> skills)
{
    private readonly IReadOnlyList<IdentitySkill> _onDemand = skills.Where(s => s.Load == SkillLoad.OnDemand).ToList();

    /// <summary>
    /// Whether there's a skill to read on demand, which is when a session gets the tool. Internal, since every public
    /// method here is a tool.
    /// </summary>
    internal bool HasAny => _onDemand.Count > 0;

    /// <summary>One of the identity's on-demand skills, read whole, or the names there are when it isn't one.</summary>
    [Description(
        "Reads one of your skills that isn't in your prompt: the list 'Skills you read when you need them' names " +
        "each and says when it's needed. Read it before you answer what it covers.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string ReadSkill(
        [Description("The skill's name as the list writes it, such as identity/skill.")]
        string name)
    {
        // LF whatever the checkout wrote, so the model is asked the same on every machine and a recording replays.
        if (_onDemand.FirstOrDefault(s => s.Name == name) is { } skill) return skill.Body.ReplaceLineEndings("\n");

        var unknown = new SkillUnknownHoles(name, string.Join(", ", _onDemand.Select(s => s.Name)));
        return MessageText.Format(SkillReadToolMessage.SkillUnknown, unknown);
    }
}
