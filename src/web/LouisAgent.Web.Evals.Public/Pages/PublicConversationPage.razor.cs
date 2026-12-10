using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Web.Evals.Client.Addresses;
using LouisAgent.Web.Evals.Public.Runs;
using LouisAgent.Web.Evals.Public.Words;
using LouisAgent.Web.Evals.Public.Words.Parts;
using LouisAgent.Web.Evals.Words;
using LouisAgent.Web.Evals.Words.Parts;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Evals.Public.Pages;

/// <summary>
/// A conversation of the run the site publishes, at /evals/run/{conversation}: one repeat at a time, turn by turn,
/// each mark with the judge's reason, read-only. A run, a conversation or a repeat the site doesn't publish is said
/// in a line, beside the way back to the Evals page.
/// </summary>
/// <remarks>
/// The turns and the repeat switch are the admin's own parts, handed the public addresses through a cascading value,
/// the Strategy the admin's pages hand theirs through, and no flip handler, so a mark is read-only and a flipped one
/// says only that a person overruled the judge.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0134-an-eval-is-one-file-of-conversations.md">ADR 0134: an eval is one file of conversations</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0107-every-section-has-an-address.md">ADR 0107: every section has an address</seealso>
public partial class PublicConversationPage
{
    private PublishedRunResult? _read;

    /// <summary>The conversation's id, from the address.</summary>
    [Parameter]
    public string Conversation { get; set; } = "";

    /// <summary>The repeat asked for, the address's last part, or none.</summary>
    [Parameter]
    public int? Repeat { get; set; }

    /// <summary>The run the site publishes.</summary>
    [Inject]
    private PublishedRun Published { get; set; } = null!;

    /// <summary>Where the repeat switch links, on the public pages.</summary>
    [Inject]
    private PublicRunAddresses Addresses { get; set; } = null!;

    /// <summary>The site the page is on, whose name its title ends with.</summary>
    [Inject]
    private PublicEvalsSite Site { get; set; } = null!;

    /// <summary>The public addresses, as the seam the admin's parts read their links through.</summary>
    private IRunAddresses Links => Addresses;

    /// <summary>The Evals page, the way back.</summary>
    private static string EvalsPage => PublicRunAddresses.EvalsPage;

    /// <summary>The conversation the address names, once the run is read.</summary>
    private ConversationRun? Held => Run?.Conversations.FirstOrDefault(c => c.Id == Conversation);

    /// <summary>The repeat on show: the one asked for, or else the first failed, the one worth reading first.</summary>
    private RepeatRun? Open => Held?.FindRepeat(Repeat);

    /// <summary>The run's id, which each turn is told.</summary>
    private string RunId => Run?.Id ?? "";

    /// <summary>The page's title, by the conversation it shows, ending with the site's name.</summary>
    private string PageTitleWords =>
        PublicEvalsWords.Fill(PublicEvalsPart.ConversationPageTitle, Conversation, Site.Name);

    /// <summary>The heading of the repeat's figures.</summary>
    private static string ThisRepeatTitle => EvalsWords.Words[EvalsPart.ThisRepeat];

    /// <summary>The figure's name for how long the repeat took.</summary>
    private static string TookName => EvalsWords.Words[EvalsPart.Took];

    /// <summary>The figure's name for what the agent's turns cost.</summary>
    private static string AgentCostName => EvalsWords.Words[EvalsPart.AgentCostName];

    /// <summary>The figure's name for the facts met.</summary>
    private static string FactsMetName => EvalsWords.Words[EvalsPart.FactsMet];

    /// <summary>The figure's name for the criteria met.</summary>
    private static string CriteriaMetName => EvalsWords.Words[EvalsPart.CriteriaMet];

    /// <summary>The run while it is being read.</summary>
    private bool Loading => _read is null;

    /// <summary>A run that couldn't be fetched or isn't a run, said in a line, never as no run.</summary>
    private bool Unreadable => _read?.Outcome == PublishedRunOutcome.Unreadable;

    /// <summary>The run the site publishes, once it is read.</summary>
    private EvalRun? Run => _read?.Run;

    /// <summary>Reads the run the site publishes, once: moving to another repeat changes only the address.</summary>
    protected override async Task OnInitializedAsync() => _read = await Published.ReadAsync();

    /// <summary>A part's words.</summary>
    private static string Word(PublicEvalsPart part) => PublicEvalsWords.Words[part];

    /// <summary>That the run holds no such conversation, or the conversation no such repeat; none when both are there.</summary>
    private string? Missing => Held switch
    {
        null => EvalsWords.Fill(EvalsPart.NoConversation, Conversation),
        _ when Open is null => EvalsWords.Fill(EvalsPart.NoRepeat, Repeat ?? 0),
        _ => null
    };

    /// <summary>"Passed after a person's flip. 1 of 2 passed. This is repeat 1.", once the repeat is read.</summary>
    private string? Head => Held is { } held && Open is { } open ? HeadOf(held, open) : null;

    /// <summary>How the conversation went, how many repeats passed, and which repeat is on show, to a visitor.</summary>
    private static string HeadOf(ConversationRun held, RepeatRun open)
    {
        var verdict = held switch
        {
            _ when held.PassedAfterAFlip() => EvalsPart.PassedAfterAPersonsFlip,
            { Passed: true } => EvalsPart.Passed,
            _ => EvalsPart.Failed
        };
        string repeats = EvalsWords.Count(held.Asked, EvalsPart.Repeat, EvalsPart.Repeats);
        return EvalsWords.Fill(EvalsPart.ConversationHead, EvalsWords.Words[verdict], held.CountPassedRepeats(),
            repeats, open.Number);
    }
}
