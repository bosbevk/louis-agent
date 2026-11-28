using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Web.Evals.Words;
using LouisAgent.Web.Evals.Words.Parts;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Evals.Components.Runs;

/// <summary>
/// How a run that didn't finish ended, said before its figures. A person's stop is no failure, so it is drawn in the
/// page's own colours; a run that could not finish is the harness failing, drawn as an error with the run's reason.
/// A finished run, or one still going, has no ending to tell.
/// </summary>
public partial class RunEnding
{
    /// <summary>The run whose ending is told.</summary>
    [Parameter, EditorRequired]
    public EvalRun Run { get; set; } = null!;

    /// <summary>How many of the eval's conversations it didn't reach, in words: "4 conversations".</summary>
    [Parameter, EditorRequired]
    public string NotRun { get; set; } = "";

    /// <summary>The title of a run a person stopped.</summary>
    private static string StoppedTitle => EvalsWords.Words[EvalsPart.StoppedTitle];

    /// <summary>That a person stopped it.</summary>
    private static string StoppedByAPerson => EvalsWords.Words[EvalsPart.StoppedByAPerson];

    /// <summary>The title of a run the harness could not finish.</summary>
    private static string CouldNotFinishTitle => EvalsWords.Words[EvalsPart.CouldNotFinishTitle];

    /// <summary>Why the harness could not go on, in the run's own words.</summary>
    private string Reason => Run.StoppedBecause ?? "";

    /// <summary>How many conversations the run didn't reach.</summary>
    private string DidNotRun => EvalsWords.Fill(EvalsPart.DidNotRun, NotRun);
}
