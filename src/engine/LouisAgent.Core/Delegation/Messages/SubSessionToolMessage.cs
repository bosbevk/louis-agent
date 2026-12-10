using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Delegation.Messages.Holes.Addresses;
using LouisAgent.Core.Delegation.Messages.Holes.Asks;
using LouisAgent.Core.Delegation.Messages.Holes.Lookups;
using LouisAgent.Core.Delegation.Messages.Holes.SubSessions;
using LouisAgent.Core.Delegation.Messages.Holes.Work.Reading;
using LouisAgent.Core.Delegation.Messages.Holes.Work.Steps;

namespace LouisAgent.Core.Delegation.Messages;

/// <summary>
/// What the ask tool tells the model, for an agent and a lookup agent alike: what went wrong and what to do instead,
/// and the line under an asked agent's answer that says who gave it and what it did.
/// </summary>
/// <remarks>
/// A footer names the child, never what it used: that goes to the ledger and the parent's turn. Numbers that change
/// from run to run would make the parent's next request differ, and a replay could no longer match it.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0007-measure-every-request.md">ADR 0007: measure every request</seealso>
public enum SubSessionToolMessage
{
    [Description("No attachment named '{Name}' in this conversation. Attached: {Attached}.")]
    AttachmentUnknown,

    [Description("Error: no peer agent named '{Agent}'. Peers (Agent:AgentPeers): {Peers}.")]
    [Holes(typeof(UnknownPeerHoles))]
    UnknownPeer,

    [Description("Error: this instance has more than one peer agent; name one of them: {Peers}.")]
    [Holes(typeof(PeerNameNeededHoles))]
    PeerNameNeeded,

    [Description("""
                 Error: this turn has already asked other agents {Max} times, the most one turn may. Finish with what you have, or ask the user.
                 """)]
    SubSessionLimit,

    [Description("""
                 Error: {Max} sub-sessions have started in the last minute outside a chat turn, the most allowed. Wait a minute and try again.
                 """)]
    SubSessionRateLimit,

    [Description("Error: {Agent}'s reply couldn't be read ({Reason}). Try again once, or do the task another way.")]
    [Holes(typeof(SubSessionUnreadableHoles))]
    SubSessionUnreadable,

    [Description("it opened no session")]
    NoSessionOpened,

    [Description("Error: {Agent} refused the sub-session (HTTP {Status}): {Reason}")]
    [Holes(typeof(SubSessionRefusedHoles))]
    SubSessionRefused,

    [Description("Error: the sub-session on {Agent} failed: {Reason}")]
    [Holes(typeof(SubSessionFailedHoles))]
    SubSessionFailed,

    [Description("""
                 Error: the sub-session on {Agent} didn't finish within {Minutes} minutes and was stopped. Try a smaller task.
                 """)]
    [Holes(typeof(SubSessionTimedOutHoles))]
    SubSessionTimedOut,

    [Description("""
                 Error: '{Address}' is a lookup agent, which works with one of your tools: name it in tool, as your voice says.
                 """)]
    [Holes(typeof(AddressHoles))]
    LookupNeedsTool,

    [Description("""
                 Error: only a lookup agent takes a tool, and '{Address}' is no lookup agent. Ask it without a tool, or give a lookup agent's address.
                 """)]
    [Holes(typeof(AddressHoles))]
    ToolOnlyForLookup,

    [Description("""
                 Error: '{Tool}' is never handed to a lookup agent: a lookup agent gets one of your working tools, not delegation or skills.
                 """)]
    [Holes(typeof(LookupToolNeverHandedDownHoles))]
    LookupToolNeverHandedDown,

    [Description(
        "Error: you don't hold a '{Tool}' tool, so you can't hand it to a lookup agent. Your tools: {Tools}.")]
    [Holes(typeof(LookupToolNotMineHoles))]
    LookupToolNotMine,

    [Description("""
        Error: no model is configured for the '{Role}' lookup agent (Agent:LookupLlms names neither it nor *). Do the task yourself.
        """)]
    [Holes(typeof(LookupNoLlmHoles))]
    LookupNoLlm,

    [Description("""
                 Error: no stronger model is left for the '{Role}' lookup agent (its list: {Models}). Treat the answer as unconfirmed, or do the task yourself.
                 """)]
    [Holes(typeof(LookupNoStrongerHoles))]
    LookupNoStronger,

    [Description("""
                 Error: this user turn has already used {Max} lookup agents, the most one turn may across every agent. Finish with what you have.
                 """)]
    [Holes(typeof(LookupLimitHoles))]
    LookupLimit,

    [Description("{Answer}\n\n[Lookup {Role} on {Llm} with {Tool}]")]
    [Holes(typeof(LookupAnswerHoles))]
    LookupAnswer,

    [Description("""
                 You stopped without writing an answer (usually: all your tool rounds were used). Don't call any more tools: answer the task now from what you found, and say what you couldn't finish.
                 """)]
    SubSessionAskForAnswer,

    [Description("""
                 Error: the sub-session on {Agent} ended without an answer twice (usually: it used all its tool rounds). Don't send the same task again: split it into smaller tasks, or tell the user what couldn't be done.
                 """)]
    SubSessionNoAnswer,

    // An address: who it reaches, or why it reaches no one.

    [Description("Error: no agent here is called '{Identity}'. The agents here: {Identities}.")]
    [Holes(typeof(AddressUnknownIdentityHoles))]
    AddressUnknownIdentity,

    [Description("Error: {Identity} has no voice of its own to answer in. Ask one of its roles: {Roles}.")]
    [Holes(typeof(AddressNoVoiceHoles))]
    AddressNoVoice,

    [Description(
        "Error: {Peer} has no agent named {Identity}, so nothing was asked. It has: {Identities}.")]
    PeerUnknownIdentity,

    [Description("""
                 Error: {Peer} refused this server's key, so nothing was asked. Tell the person their question couldn't reach {Peer} now.
                 """)]
    PeerKeyRefused,

    [Description(
        "Error: {Peer} didn't answer ({Reason}), so nothing was asked. Tell the person it couldn't be reached now.")]
    PeerUnreachable,

    [Description("Error: {Identity} has no role '{Role}'. Its roles: {Roles}.")]
    [Holes(typeof(AddressUnknownRoleHoles))]
    AddressUnknownRole,

    [Description("Error: {Identity} has no lookup agent '{Role}'. Its lookup agents: {Lookups}.")]
    [Holes(typeof(AddressUnknownLookupHoles))]
    AddressUnknownLookup,

    [Description("""
                 Error: '{Address}' names another server, and only a lookup agent takes a tool, which runs on this instance only. Give a lookup agent's address without the server, or ask the agent there without a tool.
                 """)]
    [Holes(typeof(AddressHoles))]
    LookupOnAnotherServer,

    [Description("""
                 Error: {Address} is already working on this, higher up the chain of asks ({Chain}), so asking it would go round in a loop. Answer with what you have, or ask another agent.
                 """)]
    AskInChain,

    [Description("""
        Error: asking {Address} would open an agent deeper than this instance allows ({Max} levels, Limits:Delegation:MaxDepth). Answer with what you have.
        """)]
    AskTooDeep,

    [Description("Error: {Asker} may not call {Address}. The agents it may call: {Calls}.")]
    AddressNotCallable,

    [Description("""
                 Error: '{Address}' is no agent's address. Write the agent's name, or its name and a role after a dot (acme.cook), in lowercase letters, digits and dashes.
                 """)]
    [Holes(typeof(AddressHoles))]
    AddressInvalid,

    [Description("Error: this chat speaks for no agent, so it may ask none.")]
    AskerNone,

    [Description("{Answer}\n\n[Answered by {Address}, did: {Did}]")]
    [Holes(typeof(AgentAnswerHoles))]
    AgentAnswer,

    [Description("""
                 {Answer}

                 [Answered by {Address}, did: {Did}. A new conversation: the earlier one had closed, so it remembers none of it]
                 """)]
    [Holes(typeof(AgentAnswerHoles))]
    AgentAnswerAnew,

    [Description("no tools")] AgentDidNothing,

    [Description("{Tool}: {Result}")] AgentDidCall,

    [Description("{Tool} failed: {Result}")]
    AgentDidCallFailed,

    [Description("""
                 Error: {Agent} is still answering an earlier message in this chat, so this one wasn't sent; it stays open. Wait for that answer, then send this again.
                 """)]
    [Holes(typeof(SubSessionBusyHoles))]
    SubSessionBusy,

    [Description("--- Answer {Number} ---")]
    [Holes(typeof(AgentWorkBeganHoles))]
    AgentWorkBegan,

    [Description("Asked: {Text}")]
    [Holes(typeof(AgentWorkAskedHoles))]
    AgentWorkAsked,

    [Description("Said: {Text}")]
    [Holes(typeof(AgentWorkSaidHoles))]
    AgentWorkSaid,

    [Description("Called {Tool} with {Input}")]
    [Holes(typeof(AgentWorkCalledHoles))]
    AgentWorkCalled,

    [Description("{Tool} returned: {Text}")]
    [Holes(typeof(AgentWorkReturnedHoles))]
    AgentWorkReturned,

    [Description("{Tool} failed: {Text}")]
    [Holes(typeof(AgentWorkFailedHoles))]
    AgentWorkFailed,

    [Description("[The earliest {Cut} characters are left out. What follows is the latest part.]")]
    [Holes(typeof(AgentWorkCutHoles))]
    AgentWorkCut,

    [Description("Error: no agent was asked in this chat, so there is no work to read.")]
    AgentWorkNoneAsked,

    [Description(
        "Since you last saw the work of {Address}, it was written to outside your asks, as the person you are talking with does when they carry on in its own window, so what you last saw of it is out of date. ReadAgentWork shows what happened there.")]
    [Holes(typeof(AgentWorkMovedHoles))]
    AgentWorkMovedNote,

    [Description(
        "Error: no agent was asked at '{Address}' in this chat, so it has no work to read. Asked: {Asked}.")]
    [Holes(typeof(AgentWorkNotAskedHoles))]
    AgentWorkNotAsked,

    [Description("# Agents you may ask")] AgentsYouMayAskHeading,

    [Description("These are the addresses you may pass to `AskAgent`. Any other is refused.")]
    AgentsYouMayAskIntro,

    [Description("- `{Address}`")]
    [Holes(typeof(AgentYouMayAskHoles))]
    AgentYouMayAsk
}
