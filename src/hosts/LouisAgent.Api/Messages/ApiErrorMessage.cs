using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Messages.Holes.Lookups;
using LouisAgent.Api.Messages.Holes.Opening;
using LouisAgent.Api.Messages.Holes.Settings;
using LouisAgent.Api.Messages.Holes.Turns;

namespace LouisAgent.Api.Messages;

/// <summary>Exception texts for the API area: what is wrong and how to fix it.</summary>
public enum ApiErrorMessage
{
    [Description("""
                 depth must be between 0 and {Max} (Limits:Delegation:MaxDepth): each agent asked is one level below the one that asked.
                 """)]
    [Holes(typeof(SessionDepthInvalidHoles))]
    SessionDepthInvalid,

    [Description(
        "A lookup agent can't load the '{Toolset}' toolset: a lookup agent asks no one, it does its one task.")]
    [Holes(typeof(LookupCannotAskHoles))]
    LookupCannotAsk,

    [Description("A lookup agent ('{Role}') names the one tool it gets: 'tool' is required.")]
    [Holes(typeof(LookupNeedsToolHoles))]
    LookupNeedsTool,

    [Description("'tool' is for a lookup agent: '{Role}' loads toolsets.")]
    [Holes(typeof(ToolOnlyForLookupsHoles))]
    ToolOnlyForLookups,

    [Description("""
                 '{Agent}' is already in this chain of asks ({Chain}): an agent is never asked twice in one chain, so the asks can't go round in a loop.
                 """)]
    [Holes(typeof(AgentAlreadyInChainHoles))]
    AgentAlreadyInChain,

    [Description("A lookup agent needs its parent: 'parent' names the subagent's session and turn ({Example}).")]
    [Holes(typeof(LookupNeedsParentHoles))]
    LookupNeedsParent,

    [Description("Unknown parent session '{Session}': a lookup agent runs on its subagent's own instance.")]
    [Holes(typeof(LookupParentUnknownHoles))]
    LookupParentUnknown,

    [Description("'{Tool}' is never handed to a lookup agent.")]
    [Holes(typeof(ToolNeverHandedDownHoles))]
    ToolNeverHandedDown,

    [Description("The parent session has no '{Tool}' tool: a lookup agent gets one of its subagent's own tools.")]
    [Holes(typeof(ParentLacksToolHoles))]
    ParentLacksTool,

    [Description("No toolset builds a '{Tool}' tool.")]
    [Holes(typeof(NoToolsetForToolHoles))]
    NoToolsetForTool,

    [Description("This instance runs no identity '{Name}'; it runs: {Available}.")]
    [Holes(typeof(UnknownIdentityHoles))]
    UnknownIdentity,

    [Description("Api:Sessions:Store is Mongo, so Api:Sessions:Url must name the MongoDB the chats are kept in.")]
    SessionStoreUrlMissing,

    [Description("Api:Sessions:Url isn't a MongoDB address the driver can read: {Reason}")]
    [Holes(typeof(SessionStoreUrlUnreadableHoles))]
    SessionStoreUrlUnreadable,

    [Description("""
                 Api:SiteAddress:Address is a site's whole https address with no path, such as https://example.com/; got '{Address}'.
                 """)]
    [Holes(typeof(SiteAddressNotASitesHoles))]
    SiteAddressNotASites,

    [Description("""
                 This host has accounts, and the visitors' door can't be open beside them: leave Api:Door:Identities empty, or turn the accounts off.
                 """)]
    AccountsWithTheVisitorsDoor,

    [Description("""
                 This host has accounts, and with the key check off every call would be the operator's: set Api:ApiKey, and leave Api:Auth at required, or turn the accounts off.
                 """)]
    AccountsWithTheKeyCheckOff,

    [Description("Turn {Number} of {Session} is already kept; a turn is written once.")]
    [Holes(typeof(KeptTurnHoles))]
    TurnAlreadyKept,
}
