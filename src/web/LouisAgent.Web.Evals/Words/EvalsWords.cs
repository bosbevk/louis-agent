using System.Globalization;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Answers;
using LouisAgent.Evals.Contracts.Runs.Models;
using LouisAgent.Web.Evals.Words.Parts;
using LouisAgent.Web.Usage;
using LouisAgent.Web.Words;

namespace LouisAgent.Web.Evals.Words;

/// <summary>
/// The words the eval pages' code picks, one entry a part, and how a count, a time, a cost and a count of marks are
/// said on them.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public static class EvalsWords
{
    /// <summary>Each part's words.</summary>
    public static readonly PartWords<EvalsPart, string> Words = PartWords<EvalsPart, string>.Of(part => part switch
    {
        EvalsPart.Conversation => "conversation",
        EvalsPart.Conversations => "conversations",
        EvalsPart.Repeat => "repeat",
        EvalsPart.Repeats => "repeats",
        EvalsPart.Met => "met",
        EvalsPart.NotMet => "not met",
        EvalsPart.FactNotMet => "fact not met",
        EvalsPart.Unknown => "unknown",
        EvalsPart.ToolCall => "tool call",
        EvalsPart.ToolCalls => "tool calls",
        EvalsPart.NotRunYet => "Not run yet.",
        EvalsPart.CouldNotFinish => "Could not finish",
        EvalsPart.ReplayFree => "Replay free",
        EvalsPart.RunLiveAsk => "Run live…",
        EvalsPart.NothingToReplay => "Nothing to replay yet. A replay plays a live run back.",
        EvalsPart.AskQuestion => "Run {0} live?",
        EvalsPart.AskWhat => "{0}, against the real model and the real site.",
        EvalsPart.RepeatsLabel => "Repeats",
        EvalsPart.Estimate => "About {0} for {1}, from what the last live run cost.",
        EvalsPart.CostNotKnown => "The cost isn't known yet. No live run with a price has finished.",
        EvalsPart.RunLiveAbout => "Run live, about {0}",
        EvalsPart.RunLive => "Run live",
        EvalsPart.DontRun => "Don't run",
        EvalsPart.GoingBefore => "A run of",
        EvalsPart.GoingAfter => "is going. One run goes at a time, so the others wait.",
        EvalsPart.GoingSince => "Going since {0}",
        EvalsPart.FollowTheRun => "Follow the run →",
        EvalsPart.Stopped => "Stopped",
        EvalsPart.SoFar => "So far",
        EvalsPart.Took => "Took",
        EvalsPart.AgentCostName => "The agent's cost",
        EvalsPart.JudgeCostName => "The judge's cost",
        EvalsPart.AgentModelName => "The agent's model",
        EvalsPart.JudgeModelName => "The judge",
        EvalsPart.AgentPairName => "The agent's pair",
        EvalsPart.PairLine => "{0} at {1}",
        EvalsPart.HostsOwnPair => "the host's own",
        EvalsPart.ModelLine => "{0} · {1} · thinking {2}",
        EvalsPart.NoJudge => "none",
        EvalsPart.StopTheRun => "Stop the run",
        EvalsPart.RunGoingHead =>
            "The run is going. {0} of {1} conversations are graded so far, and this page reads it again every few " +
            "seconds.",
        EvalsPart.RunStoppedHead => "{0} of {1} conversations were graded, then the run was stopped.",
        EvalsPart.StoppedTitle => "The run was stopped",
        EvalsPart.StoppedByAPerson => "A person stopped it. What was graded before is kept.",
        EvalsPart.DidNotRun => "{0} did not run.",
        EvalsPart.Flip => "Flip",
        EvalsPart.FlipToMet => "Flip to met",
        EvalsPart.FlipToNotMet => "Flip to not met",
        EvalsPart.FlipCounts => "Your answer counts in place of the judge's, and the judge's stays beside it.",
        EvalsPart.FlipNoteLabel => "Why, in one line, if you want to say",
        EvalsPart.DontFlip => "Don't flip",
        EvalsPart.FlippedTo => "You flipped this to {0}.",
        EvalsPart.APersonFlippedTo => "A person flipped this to {0}.",
        EvalsPart.JudgeSaid => "The judge said {0}, \"{1}\"",
        EvalsPart.YourNote => "Your note: {0}",
        EvalsPart.UndoTheFlip => "Undo the flip",
        EvalsPart.PassedAfterYourFlip => "Passed after your flip",
        EvalsPart.PassedAfterAPersonsFlip => "Passed after a person's flip",
        EvalsPart.Passed => "Passed",
        EvalsPart.Failed => "Failed",
        EvalsPart.ConversationHead => "{0}. {1} of {2} passed. This is repeat {3}.",
        EvalsPart.YourFlips => "Your flips",
        EvalsPart.FactInCode => "Fact, checked in code",
        EvalsPart.TheJudge => "The judge said \"{0}\"",
        EvalsPart.ThisRepeat => "This repeat",
        EvalsPart.FactsMet => "Facts met",
        EvalsPart.CriteriaMet => "Criteria met",
        EvalsPart.MetOf => "{0} of {1}",
        EvalsPart.Previous => "‹ Previous",
        EvalsPart.NextFailed => "Next failed ›",
        EvalsPart.Reload => "Reload",
        EvalsPart.InTheRunBefore => "Open this conversation in the run before",
        EvalsPart.NoRun => "This host has no run {0}.",
        EvalsPart.NoConversation => "This run has no conversation {0}.",
        EvalsPart.NoRepeat => "This conversation has no repeat {0}.",
        EvalsPart.RepeatNumber => "Repeat {0}",
        EvalsPart.MissLine => "{0} · {1} · {2}",
        EvalsPart.RepeatsPassed => "{0} of {1}",
        EvalsPart.RunsTitle => "This eval's runs",
        EvalsPart.RunPassed => "{0} of {1} passed",
        EvalsPart.CouldNotFinishTitle => "The run could not finish",
        EvalsPart.TurnNumber => "Turn {0}",
        EvalsPart.AgentsError => "The agent's error {0}",
        EvalsPart.TurnCosts => "{0} {1} · {2} {3}",
        EvalsPart.OfPassed => "of {0} passed",
        EvalsPart.CouldNotFinishGraded => "{0}: {1} of {2} graded",
        EvalsPart.OpenTheLastRun => "Open the last run →",
        EvalsPart.NoEvalsTitle => "No evals yet",
        EvalsPart.NoEvalsWhere =>
            "An eval is one file beside the agent it proves: `agents/{identity}/{name}.eval.json`.",
        EvalsPart.NoEvalsWhen => "It shows up here when the site is deployed with it.",
        EvalsPart.HowToRunAnEval => "How to run an eval",
        EvalsPart.TheGuideIsNamed => "The guide is Run an eval, in the framework's docs.",
        EvalsPart.EvalsTitle => "Evals",
        EvalsPart.EvalsLead => "One card per eval. The number is its last run.",
        EvalsPart.Loading => "Loading…",
        EvalsPart.RunTitle => "{0} · run of {1}",
        EvalsPart.RunOfDate => "run of {0}",
        EvalsPart.FinishedHead =>
            "{0} of {1} conversations passed. A conversation passes only when every one of its repeats does.",
        EvalsPart.CouldNotGoOnHead => "{0} of {1} conversations were graded, then the run could not go on.",
        EvalsPart.ThisRun => "This run",
        EvalsPart.OfThatPassed => "of {0} passed",
        EvalsPart.OfThatGradedPassed => "of {0} graded passed",
        EvalsPart.KindLabel => "Kind",
        EvalsPart.AskedWithThePage => "Asked as {0}, with the page a visitor's message carries.",
        EvalsPart.AskedWithoutThePage => "Asked as {0}, without the page a visitor's message carries.",
        EvalsPart.Regrade => "Re-grade",
        EvalsPart.RegradeTitle => "What changed in the file, and what it did",
        EvalsPart.RegradeSaid => "No agent was asked: these are the answers of",
        EvalsPart.RegradeOfRun => "the run of {0}",
        EvalsPart.RegradeNow => ", graded with the eval file as it is now.",
        EvalsPart.JudgeCalls => "Judge calls",
        EvalsPart.MarksKept => "Marks kept",
        EvalsPart.CriterionAdded => "{0} · turn {1} · a new criterion, \"{2}\"",
        EvalsPart.CriterionJudged => "Judged in each of {0}: met in {1}.",
        EvalsPart.CriterionTakenOut => "{0} · turn {1} · \"{2}\" was taken out",
        EvalsPart.CriterionTakenOutWhy => "Your flips on it stay with the run it re-graded.",
        EvalsPart.MarksKeptLine => "{0} marks kept, and your {1} flips with them",
        EvalsPart.MarksKeptWhy =>
            "Same criterion, same answer: the judge's mark and your flip carry over, free. A reworded criterion is " +
            "judged again.",
        EvalsPart.MarksAskedAgainLine => "{0} marks asked again of another judge, and your {1} flips that still hold",
        EvalsPart.MarksAskedAgainWhy => "A mark is its judge's: none is kept under another, even one answered alike.",
        EvalsPart.FactsAgain => "{0} facts checked again",
        EvalsPart.FactsAgainWhy => "Facts are code: always checked again, always free.",
        EvalsPart.LeftOut => "{0} was left out",
        EvalsPart.LeftOutWhy => "The run it re-graded has no answer to it as the file asks it now.",
        EvalsPart.RegradeReplay =>
            "Replay free plays this again: the judge's new answers were added to the recording of the live run.",
        EvalsPart.ChangeMore => "▲ {0} more than the run before",
        EvalsPart.ChangeFewer => "▼ {0} fewer than the run before",
        EvalsPart.ChangeSame => "the same as the run before",
        EvalsPart.NewBaseline => "Judged by another judge — this run establishes a new baseline",
        EvalsPart.JudgedBy => "judged by {0}",
        EvalsPart.JudgeGroupTitle => "Judged by {0}",
        EvalsPart.NowPasses => "{0} now passes",
        EvalsPart.NowFails => "{0} now fails",
        EvalsPart.NowPassesTag => "now passes",
        EvalsPart.NowFailsTag => "now fails",
        EvalsPart.ConversationsTitle => "Conversations",
        EvalsPart.LastRuns => "The last {0} runs",
        EvalsPart.TrendNote => "Conversations passed, oldest first, finished runs only.",
        EvalsPart.MissedMost => "The criteria missed most",
        EvalsPart.MissedIn => "missed in {0} of {1}",
        EvalsPart.FlippedIn => "you flipped it in {0} of {1}",
        EvalsPart.KeepFlipping => "A criterion you keep flipping wants rewording, or to be a fact.",
        EvalsPart.FlippedLately => "You flipped this criterion in {0} of the last {1} runs.",
        EvalsPart.CopyAsConversation => "Copy as conversation",
        EvalsPart.CopiedMark => "Copied ✓",
        EvalsPart.Copied => "Copied: this conversation as a block for {0}.eval.json, ready to paste and change.",
        EvalsPart.CopyRefused => "The browser didn't allow the copy. Allow the clipboard for this site and try again.",
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, null)
    });

    /// <summary>A count in words, in the one's words for one and the many's for any other: "3 repeats".</summary>
    public static string Count(int count, EvalsPart one, EvalsPart many) =>
        $"{count} {Words[count == 1 ? one : many]}";

    /// <summary>
    /// A change against the run before in words, by its sign: "▲ 1 more than the run before", "▼ 2 fewer…", or "the
    /// same as the run before".
    /// </summary>
    /// <remarks>A switch on the change's sign, one arm a case, read as a table (ADR 0051).</remarks>
    public static string SayChange(int change) => change switch
    {
        > 0 => Fill(EvalsPart.ChangeMore, change),
        < 0 => Fill(EvalsPart.ChangeFewer, -change),
        _ => Words[EvalsPart.ChangeSame]
    };

    /// <summary>
    /// A model as a run recorded it, "anthropic · claude-haiku-5-5 · thinking medium", or none for a run no judge
    /// marked.
    /// </summary>
    public static string SayModel(ResolvedModel? model) => model is null
        ? Words[EvalsPart.NoJudge]
        : Fill(EvalsPart.ModelLine, model.Provider, model.Model, model.Thinking);

    /// <summary>The pair a run was asked for, "sonnet at low", or the host's own for a run that named none.</summary>
    public static string SayPair(EvalRun run) => run.AskedModel is null || run.AskedEffort is null
        ? Words[EvalsPart.HostsOwnPair]
        : Fill(EvalsPart.PairLine, run.AskedModel, run.AskedEffort);

    /// <summary>A cost as money, or "unknown" when no one knows it, never 0 (ADR 0007).</summary>
    public static string SayCost(decimal? cost, string? currency) =>
        cost is { } amount ? UsageFormat.Money(amount, currency) : Words[EvalsPart.Unknown];

    /// <summary>How many marks were met, of how many: "2 of 3".</summary>
    public static string SayMet(MarkCount count) => Fill(EvalsPart.MetOf, count.Met, count.Of);

    /// <summary>Under a run's big number: "of 4 passed", or "of 4 graded passed" for a run that didn't finish.</summary>
    public static string SayPassedOf(EvalRun run) => Fill(
        run.Status == RunStatus.Finished ? EvalsPart.OfThatPassed : EvalsPart.OfThatGradedPassed,
        run.Conversations.Count);

    /// <summary>A part's words with its holes filled, in order, the same in every culture.</summary>
    public static string Fill(EvalsPart part, params object[] holes) =>
        string.Format(CultureInfo.InvariantCulture, Words[part], holes);

    /// <summary>A time in the browser's own time, as the overview shows a talk's: "23 Nov 2026, 08:19".</summary>
    public static string FormatLocal(DateTimeOffset at) =>
        at.ToLocalTime().ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture);

    /// <summary>
    /// A time in its two largest parts, as a person says it: "33 s", "6 min 12 s", "1 h 2 min".
    /// </summary>
    /// <remarks>A switch on the time's shape, one arm a size, so the three cases read as a table (ADR 0051).</remarks>
    public static string FormatTime(TimeSpan time) => time switch
    {
        { TotalHours: >= 1 } => $"{(int)time.TotalHours} h {time.Minutes} min",
        { TotalMinutes: >= 1 } => $"{time.Minutes} min {time.Seconds} s",
        _ => $"{time.Seconds} s"
    };
}
