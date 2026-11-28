using LouisAgent.Web.Evals.Words;
using LouisAgent.Web.Evals.Words.Parts;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Evals.Components.Evals;

/// <summary>
/// The one card a host with no eval shows: where an eval file goes, and the guide, linked when the site names its
/// docs and named in words when it doesn't.
/// </summary>
public partial class NoEvalsCard
{
    /// <summary>The guide's address in the site's docs, or none when the site names no docs.</summary>
    [Parameter]
    public string? Guide { get; set; }

    /// <summary>The card's title.</summary>
    private static string Title => EvalsWords.Words[EvalsPart.NoEvalsTitle];

    /// <summary>Where an eval's file goes, and when it shows here, in Markdown.</summary>
    private static string Where =>
        $"{EvalsWords.Words[EvalsPart.NoEvalsWhere]} {EvalsWords.Words[EvalsPart.NoEvalsWhen]}";

    /// <summary>The link to the guide.</summary>
    private static string HowToRun => EvalsWords.Words[EvalsPart.HowToRunAnEval];

    /// <summary>The guide, named where the site doesn't link it.</summary>
    private static string TheGuideIsNamed => EvalsWords.Words[EvalsPart.TheGuideIsNamed];
}
