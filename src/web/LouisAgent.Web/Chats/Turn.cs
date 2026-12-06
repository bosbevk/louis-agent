using System.Text.Json.Serialization;
using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Web.Chats.Approvals;
using LouisAgent.Web.Chats.Approvals.Skills;
using LouisAgent.Web.Chats.Calls;
using LouisAgent.Web.Usage;

namespace LouisAgent.Web.Chats;

/// <summary>One user message and the agent's streamed answer to it.</summary>
public sealed class Turn
{
    public string UserText { get; init; } = "";
    public List<string> AttachmentNames { get; init; } = [];
    public List<Block> Blocks { get; init; } = [];
    public string? StopReason { get; set; }
    public string? Error { get; set; }

    /// <summary>The toolsets the session loaded, from <c>message_start</c>; null from an older API.</summary>
    public List<string>? Toolsets { get; set; }

    /// <summary>
    /// The session's role, from <c>message_start</c>: on a subagent's sub-turn its role, on the chat's own
    /// turn its mode; null without one, or from an older API.
    /// </summary>
    public string? Role { get; set; }

    /// <summary>
    /// The newest warning of the site's budgets this turn gave, in its words; closed by the visitor, it's gone
    /// until the chat is read back again.
    /// </summary>
    public string? Warning { get; set; }

    /// <summary>
    /// Whether the turn stopped at a budget that asks to go on, from its error's kind, so the chat asks where
    /// that ask stands.
    /// </summary>
    public bool AsksToGoOn { get; set; }

    /// <summary>
    /// Where the turn's ask stands, as the chat last read it while it checks; none before the first read. It
    /// isn't saved, since it is only true while the chat is open: a reload shows the stop's own words.
    /// </summary>
    [JsonIgnore]
    public BudgetAskState? Ask { get; set; }

    /// <summary>What the turn's model requests used, from <c>message_delta.usage</c>; null for commands.</summary>
    public TurnUsage? Usage { get; set; }

    /// <summary>
    /// Whether the visitor closed this answer's caption: saved with the chat, so a reload keeps it closed.
    /// </summary>
    public bool PutAway { get; set; }

    /// <summary>
    /// Whether the server already paced this answer's words: its answer said <c>Stream-Paced: on</c>, so the
    /// page leaves its own pacer off and the words are paced once.
    /// </summary>
    public bool ServerPaced { get; set; }

    /// <summary>
    /// The calls the turn ended waiting on, each for the person's yes or no; kept, so the cards still ask after a
    /// reload.
    /// </summary>
    public List<PendingApproval> Approvals { get; init; } = [];

    /// <summary>
    /// The skills the agent made in this turn, each waiting for the person's decision; kept, so the cards still ask
    /// after a reload.
    /// </summary>
    public List<DraftedSkill> DraftedSkills { get; init; } = [];

    /// <summary>
    /// The answer's words are what came last: the turn ends in text, not in thinking or a tool call. The
    /// agent's orb speaks while they arrive.
    /// </summary>
    public bool EndsInWords => Blocks is [.., { Kind: BlockKind.Text, Text.Length: > 0 }];

    /// <summary>The agent showed a place on the page in this turn: its answer then stands beside it.</summary>
    public bool ShowedAPlace => Blocks.Any(block => ShowPageCall.PathOf(block) is not null);

    /// <summary>
    /// What the agent said in this turn, in order, a blank line between: its text, and the answer its choices or its
    /// form carried.
    /// </summary>
    public string Words => string.Join("\n\n", Blocks.Select(Said).Where(words => words.Length > 0));

    /// <summary>The words one block says: a text's own, an offer's or a form's answer, and nothing else.</summary>
    private static string Said(Block block) => block.Kind == BlockKind.Text ? block.Text : CallWords.Of(block);
}
