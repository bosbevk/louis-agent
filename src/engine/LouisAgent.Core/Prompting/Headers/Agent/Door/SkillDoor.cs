using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Prompting.Headers.Agent.Arguments;
using LouisAgent.Core.Prompting.Headers.Agent.Drafting;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Headers.Agent.Running;
using LouisAgent.Core.Prompting.Messages;
using LouisAgent.Core.Prompting.Messages.Holes.Door;

namespace LouisAgent.Core.Prompting.Headers.Agent.Door;

/// <summary>
/// The one door to every skill a chat may use: with a name alone it reads the skill, what it does, how to use
/// it, its parameters and the call it was proved with; with arguments it checks them, then runs the skill. A call that
/// doesn't fit says each problem and gives the parameters, and a name the chat can't use lists the ones it can.
/// </summary>
/// <remarks>
/// One door rather than a tool per skill: Claude Code reaches every skill through one <c>Skill</c> tool, and a model
/// picks the wrong tool more often as the list grows, so the chat's tool list stays the size it is however many
/// skills there are. Reading on demand is the Agent Skills spec's progressive disclosure.
/// </remarks>
/// <seealso href="https://mikhail.io/2025/10/claude-code-skills/">Inside Claude Code's skills</seealso>
/// <seealso href="https://agentskills.io/specification">Agent Skills: the specification</seealso>
public sealed class SkillDoor(ISkillLibrary library, SkillRunner runner)
{
    /// <summary>
    /// This chat's draft still waits for the person's decision: the chat is waiting on it, and it is still a draft,
    /// not approved or dropped since from another chat.
    /// </summary>
    public async Task<bool> AwaitsAsync(string name, IReadOnlySet<string> awaiting,
        CancellationToken cancellationToken = default) =>
        awaiting.Contains(name) && await library.HashOfAsync(name, cancellationToken) is not null;

    /// <summary>The skill read, when no arguments are given, or run with them.</summary>
    /// <param name="name">The skill's name.</param>
    /// <param name="arguments">The call's arguments; none to read the skill instead.</param>
    /// <param name="ownDrafts">The drafts the asking chat kept, each with the hash of the version it kept.</param>
    /// <param name="cancellationToken">Ends the wait for the skills' owner, and stops the skill's script.</param>
    public async Task<string> UseAsync(string name, JsonElement? arguments,
        IReadOnlyDictionary<string, SkillDraftHash> ownDrafts, CancellationToken cancellationToken = default)
    {
        try
        {
            return await library.UseAsync(name, ownDrafts,
                skill => Answer(name, skill, arguments, ownDrafts, cancellationToken), cancellationToken);
        }
        catch (SkillRefusedException refused)
        {
            return refused.Message;
        }
    }

    /// <summary>The skill read or run, or the list of skills when the chat can't use this one.</summary>
    private string Answer(string name, Skill? skill, JsonElement? arguments,
        IReadOnlyDictionary<string, SkillDraftHash> ownDrafts, CancellationToken cancellationToken)
    {
        // Core's built-in skills the model reads on demand, such as write-a-skill, have no script: read, never run.
        if (skill is null) return BuiltInSkills.TextOf(name) ?? Unknown(name, ownDrafts);
        if (arguments is not { ValueKind: not JsonValueKind.Undefined and not JsonValueKind.Null } given)
            return Read(skill);

        if (SkillArguments.Problems(skill.Parameters, given) is { Count: > 0 } problems)
        {
            var misfit = new ArgumentsDoNotFitHoles(skill.Name, string.Join(" ", problems.Select(p => p.Problem)),
                skill.Parameters.Schema.GetRawText());
            return MessageText.Format(SkillToolMessage.ArgumentsDoNotFit, misfit);
        }

        return runner.Run(skill, given, cancellationToken).Text;
    }

    /// <summary>The skill as the model reads it.</summary>
    private static string Read(Skill skill)
    {
        var read = new SkillReadHoles(skill.Name, skill.Description, skill.Instructions.Trim(),
            skill.Parameters.Schema.GetRawText(),
            SkillExample.TextOf(skill) ?? MessageText.Format(SkillToolMessage.NoExampleKept));
        return MessageText.Format(SkillToolMessage.SkillRead, read);
    }

    /// <summary>A name the chat can't use, with the ones it can: the approved skills, then its own drafts.</summary>
    private string Unknown(string name, IReadOnlyDictionary<string, SkillDraftHash> ownDrafts)
    {
        var mayUse = library.Approved.Select(skill => skill.Name).Concat(ownDrafts.Keys.Order(StringComparer.Ordinal));
        var unknown = new NoSuchSkillForThisChatHoles(name, string.Join(", ", mayUse));
        return MessageText.Format(SkillToolMessage.NoSuchSkillForThisChat, unknown);
    }
}
