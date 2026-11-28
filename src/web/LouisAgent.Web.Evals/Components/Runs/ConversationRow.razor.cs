using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Answers;
using LouisAgent.Web.Evals.Client;
using LouisAgent.Web.Evals.Words;
using LouisAgent.Web.Evals.Words.Parts;
using LouisAgent.Web.Controls.Rows;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Evals.Components.Runs;

/// <summary>
/// A conversation in a run, one line of the run's page: whether it passed, what it first asked, and for a failed one
/// which repeat failed and on what, in the first miss's own words.
/// </summary>
public partial class ConversationRow
{
    /// <summary>The eval the run belongs to.</summary>
    [Parameter, EditorRequired]
    public string Eval { get; set; } = "";

    /// <summary>The run's id.</summary>
    [Parameter, EditorRequired]
    public string Run { get; set; } = "";

    /// <summary>The conversation this row draws.</summary>
    [Parameter, EditorRequired]
    public ConversationRun Conversation { get; set; } = null!;

    /// <summary>The run against the one before, so a row says it now passes or now fails (F126.4); or none.</summary>
    [Parameter]
    public RunChange? Change { get; set; }

    /// <summary>Whether it passes now where it failed in the run before.</summary>
    private bool NowPasses => Change?.NowPass.Contains(Conversation.Id) == true;

    /// <summary>Whether it fails now where it passed in the run before.</summary>
    private bool NowFails => Change?.NowFail.Contains(Conversation.Id) == true;

    /// <summary>The pill that says it now passes.</summary>
    private static string NowPassesTag => EvalsWords.Words[EvalsPart.NowPassesTag];

    /// <summary>The pill that says it now fails.</summary>
    private static string NowFailsTag => EvalsWords.Words[EvalsPart.NowFailsTag];

    /// <summary>The conversation's own page, which the whole row links to.</summary>
    private string Open => EvalAddress.ConversationPageOf(Eval, Run, Conversation.Id);

    /// <summary>The conversation's first ask, in quotes; none for a conversation that asked nothing.</summary>
    private string? AskLine => Conversation.FindFirstAsk() is { } ask ? $"\"{ask}\"" : null;

    /// <summary>The first repeat that failed; none when every one passed.</summary>
    private RepeatRun? FailedRepeat => Conversation.FindFirstFailedRepeat();

    /// <summary>The first mark the failed repeat missed.</summary>
    private Miss? FirstMiss => FailedRepeat?.FindFirstMiss();

    /// <summary>Which repeat failed and on what; none when none did.</summary>
    private string? MissLine => FirstMiss is { } miss
        ? $"{EvalsWords.Fill(EvalsPart.RepeatNumber, FailedRepeat?.Number ?? 0)}, {MissWords}: {miss.Mark.Text}"
        : null;

    /// <summary>"fact not met" for a fact, "not met" for a criterion, whose own words say what it asked.</summary>
    private string MissWords =>
        EvalsWords.Words[FirstMiss?.Kind == MarkKind.Fact ? EvalsPart.FactNotMet : EvalsPart.NotMet];

    /// <summary>That it passed only after a person's flip.</summary>
    private static string PassedAfterYourFlip => EvalsWords.Words[EvalsPart.PassedAfterYourFlip];

    /// <summary>How many of its repeats passed, of how many.</summary>
    private string RepeatsPassed => EvalsWords.Fill(EvalsPart.RepeatsPassed, Conversation.CountPassedRepeats(),
        EvalsWords.Count(Conversation.Asked, EvalsPart.Repeat, EvalsPart.Repeats));

    /// <summary>The repeats' figure in the danger colour when the conversation failed.</summary>
    private Tone RepeatsTone => Conversation.Passed ? Tone.Plain : Tone.Danger;
}
