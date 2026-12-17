using LouisAgent.Core.Agent.Messages.Holes;
using LouisAgent.Core.Agent.Messages.Holes.Approvals;
using LouisAgent.Core.Agent.Messages.Holes.Audit;
using LouisAgent.Core.Agent.Messages.Holes.Catalog;
using LouisAgent.Core.Agent.Messages.Holes.Discovery;
using LouisAgent.Core.Agent.Messages.Holes.Replay;
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Agent.Messages.Holes.Toolsets;

namespace LouisAgent.Core.Agent.Messages;
// The message enums (src/docs/CLAUDE.md, *Messages and logging*). Each member is named for what happened, and its
// [Description] is the text, with named holes filled by MessageText.Format (or by the structured logger).

/// <summary>Exception texts for the agent area: what is wrong and how to fix it.</summary>
public enum AgentErrorMessage
{
    [Description("The answer never called {Tool}, which ends each of its answers, though it was asked {Asks} times.")]
    [Holes(typeof(OwedToolMissingHoles))]
    OwedToolMissing,

    [Description("Two tools are named '{Name}'; tool names must be unique across all toolsets.")]
    [Holes(typeof(DuplicateToolNameHoles))]
    DuplicateToolName,

    [Description("""
        Tool '{Tool}' is a {Kind}, which isn't run in this process, so no policy or audit could hold it: hand over an AIFunction.
        """)]
    [Holes(typeof(ToolNotAFunctionHoles))]
    ToolNotAFunction,

    [Description("Unknown toolset(s): {Names}. Valid names: {Valid}.")]
    [Holes(typeof(UnknownToolsetsHoles))]
    UnknownToolsets,

    [Description("Toolset '{Name}' needs {Settings} to be set on this instance.")]
    [Holes(typeof(ToolsetSettingsMissingHoles))]
    ToolsetSettingsMissing,

    [Description("Toolset '{Name}' is unavailable: {Reason}")]
    [Holes(typeof(ToolsetUnavailableHoles))]
    ToolsetUnavailable,

    [Description("'{Name}' is registered twice as a {Kind}: a pack, toolset, feed, role or prompt path has one home.")]
    [Holes(typeof(CatalogNameTwiceHoles))]
    CatalogNameTwice,

    [Description("'{Owner}' names the pack '{Name}', which isn't registered. Registered: {Registered}.")]
    [Holes(typeof(CatalogPackUnknownHoles))]
    CatalogPackUnknown,

    [Description("Packs require each other in a cycle: {Cycle}.")]
    [Holes(typeof(CatalogRequiresCycleHoles))]
    CatalogRequiresCycle,

    [Description(
        "Tool '{Tool}' is in two toolsets, '{First}' and '{Second}'; tool names are unique across all toolsets.")]
    [Holes(typeof(CatalogToolNameTwiceHoles))]
    CatalogToolNameTwice,

    [Description("Tool '{Tool}' in toolset '{Toolset}' takes the engine's own tool name.")]
    [Holes(typeof(CatalogToolNameIsTheEnginesHoles))]
    CatalogToolNameIsTheEngines,

    [Description("""
        Tool '{Tool}' of {Class} doesn't say what it does to the world: give its method a [ToolEffect], read-only or not, destructive or not, idempotent or not, open-world or not, as its code does.
        """)]
    [Holes(typeof(CatalogToolEffectUndeclaredHoles))]
    CatalogToolEffectUndeclared,

    [Description("""
        Tool '{Tool}' marks '{Field}' readable in the audit where it can't be: a readable value is one string, flag or choice the tool takes, named for no secret, marked on its property ([property: ReadableInAudit] on a positional record); take the mark off, or move it.
        """)]
    [Holes(typeof(CatalogReadableMarkMisplacedHoles))]
    CatalogReadableMarkMisplaced,

    // A tool's answers replayed: a miss never runs the tool.
    [Description(
        "No recorded answer for the tool '{Tool}' with these arguments in trial '{Trial}'. The tool was not run.")]
    [Holes(typeof(ToolReplayMissHoles))]
    ToolReplayMiss,

    [Description(
        "{Outstanding} request(s) for approval still wait for an answer; the turn goes on once each has one.")]
    [Holes(typeof(ApprovalsStillWaitingHoles))]
    ApprovalsStillWaiting,

    [Description("No answer to a request for approval is kept, so there is no turn to go on with.")]
    NoApprovalAnswers,

    [Description("The chat's history can't say which call a request for approval is for, so no answer is sent.")]
    ApprovalHistoryUnreadable,
}
