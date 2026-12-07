using LouisAgent.Evals.Contracts.Api;
using LouisAgent.Web.Controls.Charts;
using LouisAgent.Web.Evals.Client;
using LouisAgent.Web.Evals.Words;
using LouisAgent.Web.Evals.Words.Parts;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Evals.Components.Changes;

/// <summary>
/// The last eight finished runs of an eval, in a group for each judge that marked them: a bar each for how many
/// conversations passed, this run marked, and the criteria that judge's runs missed most with how often a person
/// flipped each. Two judges' marks are not one measure, so neither the bars nor the tallies mix them.
/// </summary>
/// <remarks>
/// Small multiples (Tufte): one small trend per judge on the framework's <see cref="TrendBars" />, so a change of
/// judge never reads as the agent getting better or worse. How often a criterion was flipped is said as a count, never
/// as a rate of agreement, and every count is against the runs that judge marked, so the sample shows.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0143-a-run-records-what-it-was-measured-on.md">ADR 0143: a run records what it was measured on</seealso>
public partial class RunTrend
{
    /// <summary>The tallest bar, in pixels; a bar is as tall as its share of the eval's conversations.</summary>
    private const int Tallest = 72;

    /// <summary>The eval the runs belong to.</summary>
    [Parameter, EditorRequired]
    public string Eval { get; set; } = "";

    /// <summary>The eval's runs in short.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<RunRow> Rows { get; set; } = [];

    /// <summary>The run on show, whose bar is marked.</summary>
    [Parameter, EditorRequired]
    public string Current { get; set; } = "";

    /// <summary>The last finished runs, a history for each judge that marked them; none before one finished.</summary>
    private IReadOnlyList<RunHistory> Groups => new RunHistory(Rows).SplitLastByJudge(RunHistory.Recent);

    /// <summary>Whether any judge's runs missed a criterion, so the note on flipping speaks of something.</summary>
    private bool AnyMissed => Groups.Any(group => MissedOf(group).Count > 0);

    private static string Title => EvalsWords.Fill(EvalsPart.LastRuns, RunHistory.Recent);

    private static string Note => EvalsWords.Words[EvalsPart.TrendNote];

    private static string MissedMost => EvalsWords.Words[EvalsPart.MissedMost];

    private static string KeepFlipping => EvalsWords.Words[EvalsPart.KeepFlipping];

    /// <summary>The heading of one judge's runs: "Judged by anthropic · claude-sonnet-5-5 · thinking high".</summary>
    private static string JudgedByOf(RunHistory group) =>
        EvalsWords.Fill(EvalsPart.JudgeGroupTitle, EvalsWords.SayModel(group.FindJudge()));

    /// <summary>What one judge's bars show, said to a screen reader.</summary>
    private static string LabelOf(RunHistory group) => $"{JudgedByOf(group)}. {Note}";

    /// <summary>The criteria one judge's runs missed most.</summary>
    private static IReadOnlyList<CriterionTally> MissedOf(RunHistory group) =>
        group.TallyMissedMost(RunHistory.Recent);

    /// <summary>A bar for each of one judge's runs: when it started, how many passed of how many, its page.</summary>
    private IReadOnlyList<TrendBar> BarsOf(RunHistory group) =>
    [
        .. group.Rows.Select(row => new TrendBar(EvalsWords.FormatLocal(row.StartedAt), row.Passed,
            row.Conversations, EvalAddress.RunPageOf(Eval, row.Id), row.Id == Current))
    ];

    /// <summary>
    /// "you flipped it in 2 of 5 · missed in 1 of 5", against the runs that judge marked, each part only when it
    /// happened.
    /// </summary>
    private static string HowOf(CriterionTally tally, RunHistory group)
    {
        int of = group.Rows.Count;
        var parts = new List<string>();
        if (tally.Flipped > 0) parts.Add(EvalsWords.Fill(EvalsPart.FlippedIn, tally.Flipped, of));
        if (tally.Missed > 0) parts.Add(EvalsWords.Fill(EvalsPart.MissedIn, tally.Missed, of));
        return string.Join(" · ", parts);
    }
}
