using LouisAgent.Core.Agent.Messages.Holes;
using LouisAgent.Core.Agent.Messages.Holes.Approvals;
using LouisAgent.Core.Agent.Messages.Holes.Audit;
using LouisAgent.Core.Agent.Messages.Holes.Calls;
using LouisAgent.Core.Agent.Messages.Holes.Frozen;
using LouisAgent.Core.Agent.Messages.Holes.Oversized;
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Core.Agent.Messages;

/// <summary>
/// Strings for the agent's own tools, skills and turn, returned to the model: what went wrong and what to do instead.
/// Each member is named for what happened, and its [Description] is the text, with named holes filled by
/// MessageText.Format from the record its [Holes] names (src/docs/CLAUDE.md, *Messages and logging*).
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0119-declare-name-then-pass.md">ADR 0119: named types, declared, then passed</seealso>
public enum AgentToolMessage
{
    [Description(
        "No tools are available in this session because the configured model does not support tool calling. If the " +
        "user asks you to perform an action (log time, run a skill, read or write files), say plainly that the " +
        "current model cannot do that and suggest switching to a tool-capable model. Never pretend to have " +
        "performed an action.")]
    NoToolsNotice,

    [Description(
        "[automatic notice] Your previous reply was cut off by the output limit, so any tool call you were writing " +
        "was lost and NOT run. Continue the task from where it stopped, writing large content in smaller chunks " +
        "(AppendToFile, at most ~300 lines per call).")]
    ContinueAfterCutOff,

    [Description(
        "[automatic notice] End your answer by calling {Tool} with the person's next choices, another page among " +
        "them when this one is done. Write no more words.")]
    [Holes(typeof(EndWithToolHoles))]
    EndWithTool,

    [Description(
        """
        [automatic notice] Your answer still hasn't called {Tool}, and it must end with it. If the person has read no words from you in this answer, write them first; then call {Tool} with their next choices. No other tool runs until it is called.
        """)]
    [Holes(typeof(EndWithToolHoles))]
    EndWithToolAgain,

    [Description(
        """
        Error: {Called} was NOT run: your answer owes {Tool}, and no other tool runs until it is called. Call {Tool} now.
        """)]
    [Holes(typeof(OnlyOwedToolHoles))]
    OnlyOwedTool,

    [Description(
        "Error: this tool call was cut off by the output limit before its arguments were complete, so it was NOT " +
        "run. Retrying the same call will fail the same way. Split large content into chunks of at most ~300 lines: " +
        "WriteWorkspaceFile with the first chunk, then AppendToFile for each following chunk, one call at a time, " +
        "until done.")]
    TruncatedCall,

    [Description("Error: {Tool} was NOT run: it needs every argument below. Call it again with them:\n{Missing}")]
    [Holes(typeof(ArgumentsMissingHoles))]
    ArgumentsMissing,

    [Description("- {Name}: {Meaning}")]
    [Holes(typeof(ArgumentMissingHoles))]
    ArgumentMissing,

    [Description(
        "[{Tool} returned {Chars} chars, too large to include verbatim. If exact content is needed, call it again " +
        "with narrower arguments (e.g. a specific file path).]")]
    [Holes(typeof(OversizedResultNoteHoles))]
    OversizedResultNote,

    [Description("\n... [{Chars} more chars not shown]")]
    [Holes(typeof(SummaryInputCutHoles))]
    SummaryInputCut,

    [Description(
        """
        You read one tool's output for another AI agent that cannot see it, and you report what the output holds, as a record. In output, write one line on what the tool returned, such as The page /pricing or A diff of 12 files. In facts, write each thing the output says or shows that matters to the agent's task, one to an entry, in the third person: file names, counts, errors, key values and the substance of changes. If the output looks mechanical (e.g. every line changed only by line endings or whitespace), make that a fact. Write only what the output holds. You don't answer the task, address anyone, greet, or say what you are doing.
        """)]
    SummarySystemPrompt,

    [Description(
        """
        The agent's task, to decide what matters (not yours to answer): {Request}
        Tool: {Tool}({Arguments})

        Output:
        {Output}
        """)]
    [Holes(typeof(SummaryRequestHoles))]
    SummaryRequest,

    [Description("Output: {Output}\n{Facts}")]
    [Holes(typeof(SummaryLaidOutHoles))]
    SummaryLaidOut,

    [Description("- {Fact}")]
    [Holes(typeof(SummaryFactHoles))]
    SummaryFact,

    [Description("{Note}\nSummary:\n{Summary}")]
    [Holes(typeof(SummarisedResultHoles))]
    SummarisedResult,

    [Description(
        "Skills reloaded: UseSkill reaches a skill added since now, and the next chat's system prompt and UseSkill " +
        "list it.")]
    SkillsReloaded,

    [Description(
        "Error: '{Name}' was NOT run: the user rejected it, or it is no longer offered. Don't call it again in this " +
        "chat.")]
    [Holes(typeof(ToolNoLongerOfferedHoles))]
    ToolNoLongerOffered,

    [Description(
        "Error: '{Name}' was NOT run: this chat may not use it. Tell the person it isn't something you can do here, " +
        "and don't call it again in this chat.")]
    [Holes(typeof(ToolRefusedHoles))]
    ToolRefused,

    [Description(
        "The person said no to this call, so it was not run. Tell them, and don't make it again unless they ask.")]
    ApprovalRejected,

    [Description(
        "The person wrote instead of answering, so this call was not run; don't make it again unless they ask.")]
    ApprovalNotAnswered,

    [Description("""
                 This call was approved, but the chat stopped before its result came back, so it may or may not have run. Check what it did before making it again, and tell the person.
                 """)]
    ApprovalInterrupted,

    [Description("""
                 The turn stopped before this call's result came back, so it may or may not have run. Check what it did before making it again, and tell the person.
                 """)]
    CallInterrupted,

    [Description("""
                 Audit unavailable. {Tool} was not run, because its call could not be recorded. Tool calls may be refused until the audit recovers.
                 """)]
    [Holes(typeof(AuditUnavailableHoles))]
    AuditUnavailable,

    [Description("""
                 Audit unavailable. Whether {Tool} changed anything is unknown, because its outcome could not be recorded. Don't repeat it before its state is checked. Tool calls may be refused until the audit recovers.
                 """)]
    [Holes(typeof(AuditOutcomeUnknownHoles))]
    AuditOutcomeUnknown,

    [Description("""
                 Audit unavailable. The read's result was withheld because its outcome could not be recorded. Tool calls may be refused until the audit recovers.
                 """)]
    AuditResultWithheld,
}
