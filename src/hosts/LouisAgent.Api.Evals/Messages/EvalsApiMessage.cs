using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Evals.Messages.Holes;
using LouisAgent.Api.Evals.Messages.Holes.Pairs;
using LouisAgent.Api.Evals.Messages.Holes.Runs;

namespace LouisAgent.Api.Evals.Messages;

/// <summary>
/// The eval routes' words: why a start or a flip is refused, what a cut-off run says, and the log line of a run that
/// failed
/// (ADR 0009: a text is a member of a message enum, its <c>[Description]</c> a template with named holes).
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
public enum EvalsApiMessage
{
    [Description("This host has no eval named '{Name}'.")]
    [Holes(typeof(UnknownEvalHoles))]
    UnknownEval,

    [Description("A run starts with its kind, live or replay, and its repeats, 1 or 3.")]
    StartNotRead,

    [Description("A run plays each conversation 1 or 3 times, not {Repeats}.")]
    [Holes(typeof(RepeatsNotOneOrThreeHoles))]
    RepeatsNotOneOrThree,

    [Description("A replay plays the eval's last live run back, and this eval has no live run that finished.")]
    NoLiveRunToReplay,

    [Description("A live run records as it goes so it can be replayed, and this host keeps no recordings.")]
    LiveNeedsRecordings,

    [Description("This host has nowhere to keep a run: set {Setting} to its data folder.")]
    [Holes(typeof(NowhereToKeepHoles))]
    NowhereToKeep,

    [Description("A run is already going, {Id}. One run goes at a time.")]
    [Holes(typeof(RunGoingHoles))]
    RunGoing,

    [Description("There is no run '{Id}'.")]
    [Holes(typeof(NoSuchRunHoles))]
    NoSuchRun,

    [Description("A person stopped the run. What was graded before the stop is kept.")]
    StoppedByAPerson,

    [Description("The run {Id} isn't going, so there is nothing to stop.")]
    [Holes(typeof(RunNotGoingHoles))]
    RunNotGoing,

    [Description("The run {Id} is going, and its file is being written: flip its marks once it has ended.")]
    [Holes(typeof(RunStillGoingHoles))]
    RunStillGoing,

    [Description("The run {Id} has no criterion {Criterion} on turn {Turn} of repeat {Repeat} of '{Conversation}'.")]
    [Holes(typeof(NoSuchMarkHoles))]
    NoSuchMark,

    [Description("The run {Id} has no conversation '{Conversation}'.")]
    [Holes(typeof(NoSuchConversationHoles))]
    NoSuchConversation,

    [Description("A flip's note is one line of at most {Most} characters.")]
    [Holes(typeof(NoteNotOneLineHoles))]
    NoteNotOneLine,

    [Description("A flip's body is JSON with its note, or nothing.")]
    FlipNotRead,

    [Description("The run was cut off before it ended, as when the host restarts.")]
    CutOff,

    [Description("The run {Id} failed: {Reason}")]
    [Holes(typeof(RunFailedHoles))]
    RunFailed,

    [Description("{Setting} names '{Name}', which is no profile in Llm:Profiles ({Available}).")]
    [Holes(typeof(JudgeProfileUnknownHoles))]
    JudgeProfileUnknown,

    [Description("A run's pair is a model word and an effort word together, and the effort is one of {Efforts}.")]
    [Holes(typeof(PairUnreadableHoles))]
    PairUnreadable,

    [Description("This host has no model {Pair}. Its pairs are: {Available}.")]
    [Holes(typeof(PairNotHereHoles))]
    PairNotHere,

    [Description("A replay plays a live run back, and this eval has no live run on {Pair} that finished.")]
    [Holes(typeof(NoLiveRunOnPairHoles))]
    NoLiveRunOnPair,

    [Description("""
                 The run was played on {Pair}, which answered on {Recorded} then and answers on {Now} now, so it can't be replayed. Run it live again.
                 """)]
    [Holes(typeof(ReplayModelMovedHoles))]
    ReplayModelMoved,

    [Description("""
                 The run {Run} recorded its pair as {Words}, which doesn't read as a pair, and an effort is one of {Efforts}. Run it live again.
                 """)]
    [Holes(typeof(ReplayPairUnreadableHoles))]
    ReplayPairUnreadable
}
