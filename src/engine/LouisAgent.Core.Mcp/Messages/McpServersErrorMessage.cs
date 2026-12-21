using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Connecting;
using LouisAgent.Core.Mcp.Messages.Holes.Connecting.Reads;
using LouisAgent.Core.Mcp.Messages.Holes.Failures;
using LouisAgent.Core.Mcp.Messages.Holes.Listing.Reasons;
using LouisAgent.Core.Mcp.Messages.Holes.Settings.Limits;
using LouisAgent.Core.Mcp.Messages.Holes.Settings.Servers;
using LouisAgent.Core.Mcp.Messages.Holes.Settings.Tools;

namespace LouisAgent.Core.Mcp.Messages;

/// <summary>
/// What is wrong with a server, for an exception or a toolset's reason: which setting's key is wrong and what it should
/// be, what went wrong as one was reached, and why its tools are off. None holds a server's address or its words.
/// </summary>
public enum McpServersErrorMessage
{
    [Description("""
        {Key} isn't a name of lowercase letters, digits and dashes: it is the first part of each of the server's tool names, which its first underscore ends
        """)]
    [Holes(typeof(ServerNameRefusedHoles))]
    ServerNameRefused,

    [Description("""
        {Key} isn't set: a server needs the one address its tools are reached at
        """)]
    [Holes(typeof(AddressMissingHoles))]
    AddressMissing,

    [Description("""
        {Key} isn't an http or https address; it is left out here, since an address may hold a secret
        """)]
    [Holes(typeof(AddressNotWebHoles))]
    AddressNotWeb,

    [Description("""
        {Key} holds a user or a password, which is left out here; an address is no place for a secret, and a server that asks for one is reached by marking it CarriesToken, so that the product hands the token over
        """)]
    [Holes(typeof(AddressHoldsUserHoles))]
    AddressHoldsUser,

    [Description("""
        {Key} is plain http to another machine, which anyone on the way could read and change; use https, or a server on this machine
        """)]
    [Holes(typeof(AddressPlainHttpElsewhereHoles))]
    AddressPlainHttpElsewhere,

    [Description("""
        {Key} names no tool: list the server's tools that the agent may have
        """)]
    [Holes(typeof(NoToolsNamedHoles))]
    NoToolsNamed,

    [Description("""
        {Key} names {Tool} again: name each tool once
        """)]
    [Holes(typeof(ToolNamedTwiceHoles))]
    ToolNamedTwice,

    [Description("""
        {Key} is blank: name a tool, or take the entry out
        """)]
    [Holes(typeof(ToolBlankHoles))]
    ToolBlank,

    [Description("""
        {Key} makes the tool name {Name}, which a model's provider refuses: it takes letters, digits, dashes and underscores, at most {Longest} characters; give the server a shorter name
        """)]
    [Holes(typeof(ToolNameRefusedHoles))]
    ToolNameRefused,

    [Description("""
        {Key} names the tool {Tool}, which is the name the tool that reads this server's links takes as {Reader}: leave it out of the list, or set ReadsLinks to false
        """)]
    [Holes(typeof(ReaderNameTakenHoles))]
    ReaderNameTaken,

    [Description("""
        {Key} names the guide {Skill}, which no prompt of this host holds: it is the file {File}, among a product's prompts or core's own
        """)]
    [Holes(typeof(SkillNotFoundHoles))]
    SkillNotFound,

    [Description("""
        {Key} is {Value}, which is not above zero
        """)]
    [Holes(typeof(LimitNotPositiveHoles))]
    LimitNotPositive,

    [Description("""
        {Key} is {Value}, longer than the {Longest} that can be waited for
        """)]
    [Holes(typeof(LimitTooLongHoles))]
    LimitTooLong,

    [Description("""
        {Key} is {ListTimeout}, shorter than the connect limit of {ConnectTimeout}: a list can't finish before its connection may
        """)]
    [Holes(typeof(ListLimitShorterThanConnectHoles))]
    ListLimitShorterThanConnect,

    [Description("""
        {Key} is {CallTimeout}, no longer than {ConnectKey} at {ConnectTimeout}: a call's limit must outlast the connect limit, so that a call whose connection or token never came is told that it didn't run
        """)]
    [Holes(typeof(CallLimitNoLongerThanConnectHoles))]
    CallLimitNoLongerThanConnect,

    [Description("""
        A request to another address than the one the settings name for the server {Server} was refused before it left
        """)]
    [Holes(typeof(OtherAddressRefusedHoles))]
    OtherAddressRefused,

    [Description("""
        The server {Server} sent a reply larger than the {Limit} bytes one may hold
        """)]
    [Holes(typeof(ReplyTooLargeHoles))]
    ReplyTooLarge,

    [Description("""
        The server {Server} didn't give its whole answer within {Limit}
        """)]
    [Holes(typeof(AnswerTookTooLongHoles))]
    AnswerTookTooLong,

    [Description("""
        The server {Server} still had more tools to list after the {Pages} pages a list may have
        """)]
    [Holes(typeof(ListHasTooManyPagesHoles))]
    ListHasTooManyPages,

    [Description("""
        The server {Server} gave no answer: no connection was made in time, or its session ended
        """)]
    [Holes(typeof(AnswerCutShortHoles))]
    AnswerCutShort,

    [Description("""
        The server {Server} asked for another round before it finishes the call, and a call is sent only once
        """)]
    [Holes(typeof(AskedForAnotherRoundHoles))]
    AskedForAnotherRound,

    [Description("""
        The server {Server} has nothing at the address it was asked to read
        """)]
    [Holes(typeof(ResourceNotFoundHoles))]
    ResourceNotFound,

    [Description("""
        No connection to the server {Server} could be made
        """)]
    [Holes(typeof(ServerNotReachedHoles))]
    ServerNotReached,

    [Description("""
        The last list of the server {Server} isn't the one a person accepted, so the call wasn't sent
        """)]
    [Holes(typeof(ToolsNotAcceptedHoles))]
    ToolsNotAccepted,

    [Description("""
        The server {Server} hasn't answered since this host started, and is asked again by itself
        """)]
    [Holes(typeof(ServerNotAnsweredHoles))]
    ServerNotAnswered,

    [Description("""
        The server {Server} hasn't answered since {Since}. Its tools stay, and it is asked again by itself
        """)]
    [Holes(typeof(ServerSilentSinceHoles))]
    ServerSilentSince,

    [Description("""
        {Key} names {Tools}, which the server {Server} doesn't list, or lists in a way MCP has a client leave out
        """)]
    [Holes(typeof(ToolsNotListedHoles))]
    ToolsNotListed,

    [Description("""
        {Key} names {Tools}, which the server {Server} lists more than once, so which one is meant isn't known
        """)]
    [Holes(typeof(ToolsListedTwiceHoles))]
    ToolsListedTwice,

    [Description("""
        {Key} isn't set. Read in the log what the server {Server} says of its tools, then set the key to {Hash} and start the host again
        """)]
    [Holes(typeof(HashNotSetHoles))]
    HashNotSet,

    [Description("""
        The tools of the server {Server} aren't the ones {Key} was set for. Read in the log what it says of them now, then set the key to {Hash} and start the host again
        """)]
    [Holes(typeof(HashNotMatchedHoles))]
    HashNotMatched,
}
