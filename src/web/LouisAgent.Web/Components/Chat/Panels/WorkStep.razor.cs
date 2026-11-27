using LouisAgent.Web.Chats;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Components.Chat.Panels;

/// <summary>One step of a subagent's work: a tool call, or a lookup agent it handed one page to.</summary>
public partial class WorkStep
{
    [Inject] private ChatText Text { get; set; } = null!;

    /// <summary>The tool call this step is.</summary>
    [Parameter, EditorRequired] public Block Step { get; set; } = default!;

    /// <summary>The currency a lookup agent's cost shows in.</summary>
    [Parameter] public CurrencyChoice? Currency { get; set; }

    /// <summary>The lookup agent's own tool calls, under its step.</summary>
    private IReadOnlyList<Block> LookupSteps =>
        Step.SubTurn?.Blocks.Where(block => block.Kind == BlockKind.Tool).ToList() ?? [];

    /// <summary>The lookup agent's toolsets, and its model when it named one.</summary>
    private IReadOnlyList<string> TagsOf(Delegation lookup) =>
        lookup.Llm is { } llm ? [.. lookup.Toolsets, $"{Text.OnModel} {llm}"] : lookup.Toolsets;

    /// <summary>What the lookup agent cost, and in how many requests.</summary>
    private string CostLine(TurnUsage usage) =>
        $"{UsageFormat.Cost(usage, Currency)} · {usage.Requests} {Text.Requests}";

    /// <summary>A tool call's input on one line, without its braces.</summary>
    private static string Summarise(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return "";
        string flat = string.Join(" ", json.Split('\n', StringSplitOptions.TrimEntries)).Trim('{', '}', ' ');
        return flat.Length > 60 ? flat[..60] + "…" : flat;
    }
}
