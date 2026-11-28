using LouisAgent.Web.Chats;
using LouisAgent.Web.Usage;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Turns;

/// <summary>A subagent's or lookup agent's card: who it went to, what it was asked, its work and its answer.</summary>
public partial class DelegationCard
{
    [Parameter, EditorRequired] public Delegation Delegation { get; set; } = default!;
    [Parameter, EditorRequired] public Block Block { get; set; } = default!;
    [Parameter] public bool Streaming { get; set; }
    [Parameter] public CurrencyChoice? Currency { get; set; }

    /// <summary>The images a tool gave in this turn: all an answer may show, besides a shop's own photos.</summary>
    [Parameter]
    public IReadOnlySet<string>? Shown { get; set; }

    /// <summary>It's still working while the turn streams and its call has no result yet.</summary>
    private bool Running => Streaming && Block.ToolResult is null;

    /// <summary>The card's state, for its class: still working, failed, or done.</summary>
    /// <remarks>A switch on the shape (ADR 0051), one arm per state, the first that holds winning.</remarks>
    private string Status => (Running, Failed: Block.ToolFailed || Delegation.Failed) switch
    {
        { Running: true } => "running",
        { Failed: true } => "failed",
        _ => "done"
    };

    /// <summary>The state in words, on the card's badge.</summary>
    private string StatusText => Status switch { "running" => Text.Working, "failed" => Text.Failed, _ => Text.Done };

    /// <summary>The peer actually used: named in the call, else reported by its stream or its result.</summary>
    private string Agent => Delegation.Agent is { Length: > 0 } named
        ? named
        : Block.SubAgent ?? Delegation.ResultAgent ?? Text.Subagent;

    /// <summary>Who the work went to, as the user sees it: a lookup agent's address, else the agent.</summary>
    private string Who => Delegation.Role ?? Agent;

    /// <summary>The letter in the card's avatar: "l" for a lookup agent, else who it went to.</summary>
    private string Initial => Delegation.Lookup ? "l" : Who[..1].ToUpperInvariant();

    /// <summary>The cost shown on the rolled-up line.</summary>
    private string? CostLine => Block.SubTurn?.Usage is { } usage ? UsageFormat.Cost(usage, Currency) : null;

    /// <summary>How many steps the sub-turn has taken, for the card's header.</summary>
    private string Steps(Turn sub) =>
        Text.Steps(sub.Blocks.Count(b => b.Kind == BlockKind.Tool),
            sub.Blocks.Count(b => b.Kind == BlockKind.Thinking));
}
