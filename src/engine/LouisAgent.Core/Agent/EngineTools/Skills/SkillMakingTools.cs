using System.ComponentModel;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.Core.Prompting.Headers.Agent.Drafting;
using LouisAgent.Core.Prompting.Headers.Agent.Library;

namespace LouisAgent.Core.Agent.EngineTools.Skills;

/// <summary>
/// The model's tool for making a skill: <c>CreateSkill</c> drafts it, kept only once its example has run, and
/// the chat whose turn is running notes it as its own, so it can use it at once through <c>UseSkill</c> and no other
/// chat can until the person approves it.
/// </summary>
/// <remarks>
/// The chat comes from the running turn's scope (<see cref="TurnTools"/>, an Ambient Context), as the door's does. The
/// library is asked for when first used, as the engine's skills folder is set after it is built.
/// </remarks>
/// <seealso href="https://agentskills.io/specification">Agent Skills: the specification</seealso>
internal sealed class SkillMakingTools(Func<ISkillLibrary> library)
{
    /// <summary>Makes a skill, proved by its example, as this chat's draft.</summary>
    [Description("""
                 Makes a skill you can use at once in this chat through UseSkill, and every chat once the person
                 approves it. Read the standard first, with UseSkill("write-a-skill"). A skill is a folder: its
                 SKILL.md, a JSON Schema of its parameters, and one script that reads its arguments as a JSON object
                 from stdin and prints its answer. It is kept only if the example call runs cleanly; otherwise nothing
                 is kept and the answer says what to fix.
                 """)]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public async Task<string> CreateSkill(
        [Description("The skill: its name, its SKILL.md, its parameters, its script and one example call.")]
        SkillDraft draft,
        CancellationToken cancellationToken = default)
    {
        var answer = await library().DraftAsync(draft, cancellationToken);
        if (answer.Succeeded) TurnTools.Current?.Chat.AwaitDecision(draft.Name);
        return answer.Text;
    }
}
