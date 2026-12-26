using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Messages.Holes.Held;
using LouisAgent.Cli.Messages.Holes.Screen;
using LouisAgent.Cli.Messages.Holes.Waiting;

namespace LouisAgent.Cli.Messages;

/// <summary>
/// The CLI's screen text: the banner, the prompts, a reply's status lines, a call put to the person, and what found no
/// room to wait.
/// </summary>
internal enum CliUserText
{
    [Description("=== {Name} ===")]
    [Holes(typeof(ProgramBannerHoles))]
    ProgramBanner,

    [Description("louis-agent")] FrameworkName,

    [Description("framework.louis-agent.dev")]
    FrameworkAddress,

    [Description("{Name} {Version}")]
    [Holes(typeof(NameAndVersionHoles))]
    NameAndVersion,

    [Description("Runs on {Framework}")]
    [Holes(typeof(RunsOnHoles))]
    RunsOn,

    [Description("Type 'exit' to quit; Ctrl+C stops a reply; /help lists the commands")]
    BannerHelp,

    [Description("""
                 - exit: ends the chat
                 - Ctrl+C: stops a reply; with none running, ends the chat
                 """)]
    WaysToLeave,

    [Description("You: ")] YouPrompt,

    [Description("\nAssistant: ")] AssistantPrompt,

    [Description("\nAssistant\n")] AssistantRow,

    [Description("Thinking\n")] ThinkingRow,

    [Description("Answer\n")] AnswerRow,

    [Description("Thinking")] WaitingForModel,

    [Description("Running {Name}")]
    [Holes(typeof(RunningToolHoles))]
    RunningTool,

    [Description("Running {Count} tools")]
    [Holes(typeof(RunningToolsHoles))]
    RunningTools,

    [Description("\n[stopped]\n")] Stopped,

    [Description("\nError: {Reason}\n")]
    [Holes(typeof(TurnErrorHoles))]
    TurnError,

    [Description("Error: {Reason}")]
    [Holes(typeof(PromptErrorHoles))]
    PromptError,

    [Description("  > {Name} {Arguments}")]
    [Holes(typeof(ToolCallStatusHoles))]
    ToolCallStatus,

    [Description("    {Outcome}: {Result}")]
    [Holes(typeof(ToolResultStatusHoles))]
    ToolResultStatus,

    [Description("    {Outcome}, {Call}: {Result}")]
    [Holes(typeof(NamedToolResultStatusHoles))]
    NamedToolResultStatus,

    [Description("outside text: {FirstLine}")]
    [Holes(typeof(OutsideAnswerHoles))]
    OutsideAnswer,

    [Description("done")] ToolDone,

    [Description("failed")] ToolFailed,

    [Description("refused")] ToolRefused,

    [Description("you said no")] PersonSaidNo,

    [Description("not run")] ToolNotRun,

    [Description("you didn't answer every question")]
    QuestionLeftUnanswered,

    [Description("may have run")] ToolMayHaveRun,

    [Description("it stopped before its answer came. Check before you repeat it")]
    StoppedBeforeItsAnswer,

    [Description("  ? Run {Name} {Arguments}? [y] yes, [a] yes for this chat, [n] no: ")]
    [Holes(typeof(AskToRunHoles))]
    AskToRun,

    [Description("  ? Run {Name} {Arguments}? [y] yes, [n] no: ")]
    [Holes(typeof(AskToRunHoles))]
    AskToRunEachTime,

    [Description("waiting for a yes")] WaitingForYes,

    [Description("Run {Name} {Arguments}?")]
    [Holes(typeof(AskToRunHoles))]
    CallToRun,

    [Description("  {Name}? [y] yes, [a] yes for this chat, [n] no: ")]
    [Holes(typeof(AnswerKeysHoles))]
    AnswerKeys,

    [Description("  {Name}? [y] yes, [n] no: ")]
    [Holes(typeof(AnswerKeysHoles))]
    AnswerKeysEachTime,

    [Description("""
                 Older log messages left out: {Count}. An error may be among them. With Agent:LogDirectory set, the run's log file has them.
                 """)]
    [Holes(typeof(LogMessagesLeftOutHoles))]
    LogMessagesLeftOut,

    [Description("Older lines from this program left out: {Count}.")]
    [Holes(typeof(ProgramLinesLeftOutHoles))]
    ProgramLinesLeftOut
}
