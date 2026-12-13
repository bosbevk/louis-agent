namespace LouisAgent.Web.Evals.Words.Parts;

/// <summary>
/// The parts of the eval pages whose words the code picks, each with its words in <see cref="EvalsWords"/>.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public enum EvalsPart
{
    /// <summary>One conversation.</summary>
    Conversation,

    /// <summary>Many conversations.</summary>
    Conversations,

    /// <summary>One repeat.</summary>
    Repeat,

    /// <summary>Many repeats.</summary>
    Repeats,

    /// <summary>A mark that was met, as a screen reader says it.</summary>
    Met,

    /// <summary>A mark that wasn't met, as a screen reader says it.</summary>
    NotMet,

    /// <summary>A fact a turn didn't meet, as a failed row names its first miss.</summary>
    FactNotMet,

    /// <summary>One tool call, as a turn's fold counts them.</summary>
    ToolCall,

    /// <summary>More tool calls than one.</summary>
    ToolCalls,

    /// <summary>A figure the run can't give, such as a cost with no price.</summary>
    Unknown,

    /// <summary>An eval that has never been run.</summary>
    NotRunYet,

    /// <summary>A run that stopped before its end.</summary>
    CouldNotFinish,

    /// <summary>The card's button that starts a free replay.</summary>
    ReplayFree,

    /// <summary>The card's button that opens the ask before a live run.</summary>
    RunLiveAsk,

    /// <summary>Why a card with no live run offers no replay.</summary>
    NothingToReplay,

    /// <summary>The ask's question, with the eval's name.</summary>
    AskQuestion,

    /// <summary>What a live run plays, with the eval's conversations.</summary>
    AskWhat,

    /// <summary>The name of the repeats' choice.</summary>
    RepeatsLabel,

    /// <summary>The estimate, with the money and the repeats chosen.</summary>
    Estimate,

    /// <summary>What the ask says when there is no estimate.</summary>
    CostNotKnown,

    /// <summary>The ask's button with the estimate in it.</summary>
    RunLiveAbout,

    /// <summary>The ask's button when there is no estimate.</summary>
    RunLive,

    /// <summary>The ask's button that closes it.</summary>
    DontRun,

    /// <summary>The words before the going eval's name, above the cards.</summary>
    GoingBefore,

    /// <summary>The words after the going eval's name.</summary>
    GoingAfter,

    /// <summary>When a going run started, on its card.</summary>
    GoingSince,

    /// <summary>The link from a going run's card to its page.</summary>
    FollowTheRun,

    /// <summary>A card whose last run a person stopped.</summary>
    Stopped,

    /// <summary>The name of a running run's time figure, on the run's page.</summary>
    SoFar,

    /// <summary>The name of an ended run's time figure.</summary>
    Took,

    /// <summary>The name of what the agent's turns cost.</summary>
    AgentCostName,

    /// <summary>The name of what judging the turns cost.</summary>
    JudgeCostName,

    /// <summary>The name of the model the agent answered on.</summary>
    AgentModelName,

    /// <summary>The name of the model that judged the run.</summary>
    JudgeModelName,

    /// <summary>The name of the model and effort the agent was asked to answer on.</summary>
    AgentPairName,

    /// <summary>A pair as it was asked for: its model word and its effort word.</summary>
    PairLine,

    /// <summary>What a run asked for no pair says for its pair.</summary>
    HostsOwnPair,

    /// <summary>A model as the run recorded it: its provider, its id and how hard it thought.</summary>
    ModelLine,

    /// <summary>What a run graded by no judge says for its judge.</summary>
    NoJudge,

    /// <summary>The button that stops a going run.</summary>
    StopTheRun,

    /// <summary>The line under a going run's heading, with what is graded of how many.</summary>
    RunGoingHead,

    /// <summary>The line under a stopped run's heading, with what was graded of how many.</summary>
    RunStoppedHead,

    /// <summary>The title of a stopped run's box.</summary>
    StoppedTitle,

    /// <summary>What a stopped run's box says first.</summary>
    StoppedByAPerson,

    /// <summary>How many conversations did not run, in a run's ending.</summary>
    DidNotRun,

    /// <summary>The button on a criterion that opens its flip.</summary>
    Flip,

    /// <summary>The flip box's button, and its question, for a mark the judge said was not met.</summary>
    FlipToMet,

    /// <summary>The same for a mark the judge said was met.</summary>
    FlipToNotMet,

    /// <summary>What a flip does, said beside its question.</summary>
    FlipCounts,

    /// <summary>The label of the flip's note.</summary>
    FlipNoteLabel,

    /// <summary>The flip box's button that closes it and sends nothing.</summary>
    DontFlip,

    /// <summary>What a flipped mark was flipped to: met or not met.</summary>
    FlippedTo,

    /// <summary>What a flipped mark was flipped to, on a page where no one can undo it, so not said as yours.</summary>
    APersonFlippedTo,

    /// <summary>What the judge said of a flipped mark, and why.</summary>
    JudgeSaid,

    /// <summary>The note a person left with a flip.</summary>
    YourNote,

    /// <summary>The button that puts the judge's answer back.</summary>
    UndoTheFlip,

    /// <summary>A conversation that passed only because of the reader's own flip, as the admin says it.</summary>
    PassedAfterYourFlip,

    /// <summary>A conversation that passed only because of a person's flip, as anyone else is told it.</summary>
    PassedAfterAPersonsFlip,

    /// <summary>A conversation that passed.</summary>
    Passed,

    /// <summary>A conversation that failed.</summary>
    Failed,

    /// <summary>The line under a conversation's heading: how it went, its repeats, the one on show.</summary>
    ConversationHead,

    /// <summary>The name of how many marks of a repeat a person flipped.</summary>
    YourFlips,

    /// <summary>Under a fact's mark: who checked it.</summary>
    FactInCode,

    /// <summary>Under a criterion's mark: the judge's line of why.</summary>
    TheJudge,

    /// <summary>The title of a repeat's own figures.</summary>
    ThisRepeat,

    /// <summary>The name of how many facts were met.</summary>
    FactsMet,

    /// <summary>The name of how many criteria were met.</summary>
    CriteriaMet,

    /// <summary>How many of how many: "3 of 5".</summary>
    MetOf,

    /// <summary>The link to the conversation before, in the run's order.</summary>
    Previous,

    /// <summary>The link to the next conversation that failed.</summary>
    NextFailed,

    /// <summary>The button that reads the page's run again.</summary>
    Reload,

    /// <summary>The link to the same conversation in the run before.</summary>
    InTheRunBefore,

    /// <summary>A run the host doesn't have.</summary>
    NoRun,

    /// <summary>A conversation the run doesn't hold.</summary>
    NoConversation,

    /// <summary>A repeat the conversation doesn't hold.</summary>
    NoRepeat,

    /// <summary>A repeat by its number, as a conversation's miss names it.</summary>
    RepeatNumber,

    /// <summary>A failed conversation's first miss: which repeat, not met or fact not met, and the mark's own words.</summary>
    MissLine,

    /// <summary>How many of a conversation's repeats passed, of how many.</summary>
    RepeatsPassed,

    /// <summary>The title of an eval's runs, at the foot of a run's page.</summary>
    RunsTitle,

    /// <summary>How many of a run's conversations passed, of how many.</summary>
    RunPassed,

    /// <summary>The title of a run the harness could not finish.</summary>
    CouldNotFinishTitle,

    /// <summary>A turn's title, by its number.</summary>
    TurnNumber,

    /// <summary>The agent's error on a turn, before its own words.</summary>
    AgentsError,

    /// <summary>What a turn cost the agent and the judge, each by its name.</summary>
    TurnCosts,

    /// <summary>Under an eval's big number: of how many conversations, passed.</summary>
    OfPassed,

    /// <summary>A run that could not finish, and how many of its conversations were graded.</summary>
    CouldNotFinishGraded,

    /// <summary>The link to an eval's last run.</summary>
    OpenTheLastRun,

    /// <summary>The title of the card when the host has no eval.</summary>
    NoEvalsTitle,

    /// <summary>Where an eval's file goes, in Markdown.</summary>
    NoEvalsWhere,

    /// <summary>When an eval shows on the page.</summary>
    NoEvalsWhen,

    /// <summary>The link to the guide that runs an eval.</summary>
    HowToRunAnEval,

    /// <summary>The guide that runs an eval, named where the site doesn't link it.</summary>
    TheGuideIsNamed,

    /// <summary>The evals' page's title, and the first crumb back to it.</summary>
    EvalsTitle,

    /// <summary>What the evals' page shows, under its title.</summary>
    EvalsLead,

    /// <summary>A page still reading what it shows.</summary>
    Loading,

    /// <summary>A run's page's title: its eval, and when it started.</summary>
    RunTitle,

    /// <summary>A run by when it started, as the way back names it.</summary>
    RunOfDate,

    /// <summary>A finished run's head: how many passed of how many, and what passing means.</summary>
    FinishedHead,

    /// <summary>A run the harness could not finish: how many were graded of how many.</summary>
    CouldNotGoOnHead,

    /// <summary>The title of a run's own figures.</summary>
    ThisRun,

    /// <summary>Under a run's big number when it finished: of how many, passed.</summary>
    OfThatPassed,

    /// <summary>Under a run's big number when it didn't: of how many graded, passed.</summary>
    OfThatGradedPassed,

    /// <summary>A run's kind's label: live or replay.</summary>
    KindLabel,

    /// <summary>Who a run asked, with the page a visitor's message carries.</summary>
    AskedWithThePage,

    /// <summary>Who a run asked, without the page a visitor's message carries.</summary>
    AskedWithoutThePage,

    /// <summary>The button that re-grades a run that has ended.</summary>
    Regrade,

    /// <summary>The title of a re-graded run's changes.</summary>
    RegradeTitle,

    /// <summary>What a re-graded run is, before the link to the run it re-graded.</summary>
    RegradeSaid,

    /// <summary>The link to the run it re-graded.</summary>
    RegradeOfRun,

    /// <summary>After the link: what they were graded with.</summary>
    RegradeNow,

    /// <summary>The name of how many judge calls a re-grade made.</summary>
    JudgeCalls,

    /// <summary>The name of how many marks a re-grade kept.</summary>
    MarksKept,

    /// <summary>A criterion added to a turn.</summary>
    CriterionAdded,

    /// <summary>How an added criterion was judged.</summary>
    CriterionJudged,

    /// <summary>A criterion taken out of a turn.</summary>
    CriterionTakenOut,

    /// <summary>What a criterion taken out leaves.</summary>
    CriterionTakenOutWhy,

    /// <summary>The marks a re-grade kept, and the flips with them.</summary>
    MarksKeptLine,

    /// <summary>Why a mark is kept.</summary>
    MarksKeptWhy,

    /// <summary>The marks a re-grade under another judge asked again, and the flips that still hold.</summary>
    MarksAskedAgainLine,

    /// <summary>Why no mark is kept under another judge.</summary>
    MarksAskedAgainWhy,

    /// <summary>The facts a re-grade checked again.</summary>
    FactsAgain,

    /// <summary>Why facts are checked again.</summary>
    FactsAgainWhy,

    /// <summary>A conversation a re-grade left out.</summary>
    LeftOut,

    /// <summary>Why it was left out.</summary>
    LeftOutWhy,

    /// <summary>What a re-grade leaves for a replay.</summary>
    RegradeReplay,

    /// <summary>A run that passed more than the run before.</summary>
    ChangeMore,

    /// <summary>A run that passed fewer.</summary>
    ChangeFewer,

    /// <summary>A run that passed as many.</summary>
    ChangeSame,

    /// <summary>A run marked by another judge than the run before, which is not compared with it.</summary>
    NewBaseline,

    /// <summary>The judge a run in a list was marked by.</summary>
    JudgedBy,

    /// <summary>The heading over one judge's runs in the trend of the last runs.</summary>
    JudgeGroupTitle,

    /// <summary>The conversations that now pass, named.</summary>
    NowPasses,

    /// <summary>The conversations that now fail, named.</summary>
    NowFails,

    /// <summary>The tag on a row that now passes.</summary>
    NowPassesTag,

    /// <summary>The tag on a row that now fails.</summary>
    NowFailsTag,

    /// <summary>The title of a run's conversations.</summary>
    ConversationsTitle,

    /// <summary>The title of the last runs' trend.</summary>
    LastRuns,

    /// <summary>What the trend's bars are.</summary>
    TrendNote,

    /// <summary>The title of the criteria missed most.</summary>
    MissedMost,

    /// <summary>How often a criterion was missed lately.</summary>
    MissedIn,

    /// <summary>How often a person flipped it lately.</summary>
    FlippedIn,

    /// <summary>What a criterion flipped again and again asks for.</summary>
    KeepFlipping,

    /// <summary>On a flipped mark: how often its criterion was flipped lately.</summary>
    FlippedLately,

    /// <summary>The button that copies a conversation for the eval file.</summary>
    CopyAsConversation,

    /// <summary>The button once the copy was made.</summary>
    CopiedMark,

    /// <summary>What was copied, and where it goes.</summary>
    Copied,

    /// <summary>A copy the browser didn't allow.</summary>
    CopyRefused
}
