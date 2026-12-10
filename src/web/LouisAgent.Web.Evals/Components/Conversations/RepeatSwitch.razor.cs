using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Web.Evals.Client.Addresses;
using LouisAgent.Web.Evals.Words;
using LouisAgent.Web.Evals.Words.Parts;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Evals.Components.Conversations;

/// <summary>Picks which of a conversation's repeats is on show, by linking each one's own address.</summary>
public partial class RepeatSwitch
{
    /// <summary>The conversation whose repeats it switches between.</summary>
    [Parameter, EditorRequired]
    public ConversationRun Conversation { get; set; } = null!;

    /// <summary>Where the page that draws the switch links a repeat.</summary>
    [CascadingParameter]
    public IRunAddresses Addresses { get; set; } = null!;

    /// <summary>The number of the repeat on show.</summary>
    [Parameter, EditorRequired]
    public int Open { get; set; }

    /// <summary>What the switch picks among, said to a screen reader.</summary>
    private static string Label => EvalsWords.Words[EvalsPart.RepeatsLabel];

    /// <summary>Whether a repeat is the one on show.</summary>
    private bool IsOpen(RepeatRun repeat) => repeat.Number == Open;

    /// <summary>A repeat by its number.</summary>
    private static string NameOf(RepeatRun repeat) => EvalsWords.Fill(EvalsPart.RepeatNumber, repeat.Number);

    /// <summary>A repeat's own address.</summary>
    private string PageOf(RepeatRun repeat) => Addresses.ConversationPageOf(Conversation.Id, repeat.Number);
}
