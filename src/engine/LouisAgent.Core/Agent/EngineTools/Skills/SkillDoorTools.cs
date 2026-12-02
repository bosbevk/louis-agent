using System.ComponentModel;
using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.Core.Prompting.Headers.Agent.Door;
using LouisAgent.Core.Prompting.Headers.Agent.Drafting;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Messages;
using LouisAgent.Core.Prompting.Messages.Holes.Door;

namespace LouisAgent.Core.Agent.EngineTools.Skills;

/// <summary>
/// The one door to every skill, as a tool in every chat: <c>UseSkill</c> reads a skill by its name, or runs it
/// with arguments, for the chat whose turn is running, so it reaches that chat's drafts and no other's, and none of
/// them while it waits for the person's decision.
/// </summary>
/// <remarks>
/// The chat comes from the running turn's scope (<see cref="TurnTools"/>, an Ambient Context, as the round limit's
/// final request reads its tools), since a tool call carries only its arguments. The door is made when first used, as
/// the engine's skills folder is set after it is built.
/// </remarks>
/// <seealso href="https://agentskills.io/specification">Agent Skills: the specification</seealso>
internal sealed class SkillDoorTools(Func<SkillDoor> door)
{
    /// <summary>The names no chat drafted, for a call made outside a turn.</summary>
    private static readonly IReadOnlySet<string> NoDrafts = new HashSet<string>();

    /// <summary>No kept drafts, for a call made outside a turn.</summary>
    private static readonly IReadOnlyDictionary<string, SkillDraftHash> NoneKept =
        new Dictionary<string, SkillDraftHash>();

    /// <summary>Reads a skill by its name, or runs it with arguments.</summary>
    [Description("""
                 Uses one of your skills. Give its name alone to read it: what it does, how to use it, its parameters
                 and the call it was proved with. Give its name and arguments, a JSON object of its parameters, to run
                 it and get its answer. A skill you made in this chat waits for the person to say whether it may be
                 used; once they keep it for this chat or approve it, it is yours to use. A name you can't use gets the
                 list of every skill you can.
                 The approved skills:
                 """)]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public async Task<string> UseSkill(
        [Description("The skill's name, as listed, or as you made it in this chat.")]
        string name,
        [Description("A JSON object of the skill's parameters, to run it; leave it out to read the skill.")]
        [JsonObjectValue] JsonElement? arguments = null,
        CancellationToken cancellationToken = default)
    {
        // A draft this chat made can't be used until the person decides about it.
        var awaiting = TurnTools.Current?.Chat.DraftsAwaitingDecision ?? NoDrafts;
        if (await door().AwaitsAsync(name, awaiting, cancellationToken))
        {
            var waiting = new DraftDecidedHoles(name);
            return MessageText.Format(SkillToolMessage.DraftAwaitsDecision, waiting);
        }

        return await door().UseAsync(name, arguments, TurnTools.Current?.Drafts ?? NoneKept, cancellationToken);
    }
}
