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
/// The public Evals page, at /evals: how an agent is tested, then the one run the site publishes, read-only, said to
/// be a snapshot with the day it ran, its commit, its models and why it was picked. A site that publishes none, or
/// whose run can't be read, says so in a line.
/// </summary>
/// <remarks>
/// The run's conversations are the admin's own parts, handed the public addresses through a cascading value, the
/// Strategy the admin's pages hand theirs through, so the two pages draw a run alike and link where each belongs.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0134-an-eval-is-one-file-of-conversations.md">ADR 0134: an eval is one file of conversations</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0125-a-site-is-configured-framework-components.md">ADR 0125: a site is configured framework components</seealso>
public partial class PublicEvalsPage
{
    private PublishedRunResult? _read;

    /// <summary>The run the site publishes, and the note beside it.</summary>
    [Inject]
    private PublishedRun Published { get; set; } = null!;

    /// <summary>Where a conversation's row links, on the public pages.</summary>
    [Inject]
    private PublicRunAddresses Addresses { get; set; } = null!;

    /// <summary>The site the page is on, whose names its title is made of.</summary>
    [Inject]
    private PublicEvalsSite Site { get; set; } = null!;

    /// <summary>The public addresses, as the seam the admin's parts read their links through.</summary>
    private IRunAddresses Links => Addresses;

    /// <summary>The page's title: the name the site gives it, then the site's own.</summary>
    private string PageTitleWords => PublicEvalsWords.Fill(PublicEvalsPart.PageTitle, Site.PageName, Site.Name);

    /// <summary>The figure's name for how many times each conversation was played.</summary>
    private static string RepeatsName => EvalsWords.Words[EvalsPart.RepeatsLabel];

    /// <summary>The figure's name for what the agent's turns cost.</summary>
    private static string AgentCostName => EvalsWords.Words[EvalsPart.AgentCostName];

    /// <summary>The figure's name for what judging the turns cost.</summary>
    private static string JudgeCostName => EvalsWords.Words[EvalsPart.JudgeCostName];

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

    /// <summary>Reads the run the site publishes, and its note.</summary>
    protected override async Task OnInitializedAsync() => _read = await Published.ReadAsync();

    /// <summary>A part's words.</summary>
    private static string Word(PublicEvalsPart part) => PublicEvalsWords.Words[part];

    /// <summary>That the run is a snapshot, the day it ran, and its commit and why when a note says them.</summary>
    private string SnapshotOf(EvalRun run)
    {
        string day = PublicEvalsWords.FormatDay(run.StartedAt);
        return _read?.Note is { } note
            ? PublicEvalsWords.Fill(PublicEvalsPart.Snapshot, day, note.Commit, note.Why)
            : PublicEvalsWords.Fill(PublicEvalsPart.SnapshotWithoutNote, day);
    }

    /// <summary>Which model the agent answered on, and which judged it.</summary>
    private static string ModelsOf(EvalRun run) => PublicEvalsWords.Fill(PublicEvalsPart.Models,
        EvalsWords.SayModel(run.AgentModel), EvalsWords.SayModel(run.JudgeModel));

    /// <summary>How many of the run's conversations passed, its big number.</summary>
    private static string PassedOf(EvalRun run) => $"{run.Passed}";

    /// <summary>How many times the run asked each conversation.</summary>
    private static string RepeatsOf(EvalRun run) => $"{run.Repeats}";
}
