using LouisAgent.Web.Chats;
using LouisAgent.Web.Controls.Trails;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Components.Chat.Panels;

/// <summary>One piece of work a chat handed out, with its steps as they happen and what it cost.</summary>
public partial class WorkItem
{
    [Inject] private ChatText Text { get; set; } = null!;

    /// <summary>What the call said: its toolsets, its task and whether it continued one.</summary>
    [Parameter, EditorRequired]
    public Delegation Delegation { get; set; } = default!;

    /// <summary>The call itself, holding the subagent's own turn.</summary>
    [Parameter, EditorRequired]
    public Block Block { get; set; } = default!;

    /// <summary>The role the work went to, else the peer.</summary>
    [Parameter, EditorRequired]
    public string Who { get; set; } = "";

    /// <summary>The card's state: <c>running</c>, <c>failed</c> or <c>done</c>.</summary>
    [Parameter, EditorRequired]
    public string Status { get; set; } = "";

    /// <summary>The site's picture beside it; with none, there isn't one.</summary>
    [Parameter]
    public string? Avatar { get; set; }

    /// <summary>The currency its costs show in.</summary>
    [Parameter]
    public CurrencyChoice? Currency { get; set; }

    /// <summary>The subagent's tool calls so far.</summary>
    private List<Block> Steps => Block.SubTurn?.Blocks.Where(b => b.Kind == BlockKind.Tool).ToList() ?? [];

    /// <summary>How many times the subagent has stopped to think.</summary>
    private int Thoughts => Block.SubTurn?.Blocks.Count(b => b.Kind == BlockKind.Thinking) ?? 0;

    /// <summary>Where the work stands, by the status the panel hands down.</summary>
    private TrailState State => Status switch
    {
        "running" => TrailState.Waiting,
        "failed" => TrailState.Failed,
        _ => TrailState.Done
    };

    /// <summary>Where it stands, in the chat's words.</summary>
    private string StateText => State switch
    {
        TrailState.Waiting => Text.Working,
        TrailState.Failed => Text.Failed,
        _ => Text.Done
    };

    /// <summary>The line before the first step: starting while it runs, a dash once it ended with none.</summary>
    private string NoStepsYet => State == TrailState.Waiting ? $"{Text.Starting}…" : "—";

    /// <summary>What the work cost, and in how many requests.</summary>
    private string CostLine(TurnUsage usage) =>
        $"{Text.Cost} {UsageFormat.Cost(usage, Currency)} · {usage.Requests} {Text.Requests}";
}
