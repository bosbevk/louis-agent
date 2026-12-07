using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Answers;
using LouisAgent.Web.Controls.Rows;
using LouisAgent.Web.Evals.Client;
using LouisAgent.Web.Evals.Words;
using LouisAgent.Web.Evals.Words.Parts;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Evals.Components.Changes;

/// <summary>
/// One line under a run's heading: how many more or fewer conversations passed than the run before, which run that
/// was, and which conversations now pass and now fail. Under another judge it says this run starts a new baseline,
/// and still links the run before.
/// </summary>
/// <remarks>
/// Compared with the run before, as <c>RunHistory</c> finds it, the way Braintrust colour-codes a comparison: green
/// for an improvement, red for a regression. The change is the run's own answer (<see cref="EvalRun.CompareWith" />).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0143-a-run-records-what-it-was-measured-on.md">ADR 0143: a run records what it was measured on</seealso>
public partial class RunChangeLine
{
    /// <summary>The eval the runs belong to.</summary>
    [Parameter, EditorRequired]
    public string Eval { get; set; } = "";

    /// <summary>
    /// The run, against the one before; none with no run before, or when another judge marked the run before.
    /// </summary>
    [Parameter]
    public RunChange? Change { get; set; }

    /// <summary>The run before, read whole, or none.</summary>
    [Parameter]
    public EvalRun? Before { get; set; }

    /// <summary>That another judge marked this run, before the run before's link in brackets.</summary>
    private static string NewBaseline => $"{EvalsWords.Words[EvalsPart.NewBaseline]} (";

    /// <summary>How many more or fewer passed than in the run before, in words.</summary>
    private static string SayOf(RunChange change) => EvalsWords.SayChange(change.PassedNow - change.PassedBefore);

    /// <summary>Better in the theme's green, worse in its red, the same in the body's colour.</summary>
    private static Tone ToneOf(RunChange change) => (change.PassedNow - change.PassedBefore) switch
    {
        > 0 => Tone.Good,
        < 0 => Tone.Danger,
        _ => Tone.Plain
    };

    /// <summary>When the run before started, which links to it.</summary>
    private static string DateOf(EvalRun before) => EvalsWords.FormatLocal(before.StartedAt);

    /// <summary>The run before's own page.</summary>
    private string PageOf(EvalRun before) => EvalAddress.RunPageOf(Eval, before.Id);

    /// <summary>What follows the run before's link: the bracket closed, and which now pass or now fail.</summary>
    private static string AfterTheLink(RunChange change) => $"){Named(change)}";

    /// <summary>" · guide-bank now passes · guide-pricing now fails", each part only when it names one.</summary>
    private static string Named(RunChange change)
    {
        var parts = new List<string>();
        if (change.NowPass.Count > 0)
            parts.Add(EvalsWords.Fill(EvalsPart.NowPasses, string.Join(", ", change.NowPass)));
        if (change.NowFail.Count > 0) parts.Add(EvalsWords.Fill(EvalsPart.NowFails, string.Join(", ", change.NowFail)));
        return string.Concat(parts.Select(part => $" · {part}"));
    }
}
