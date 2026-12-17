using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Calls;
using LouisAgent.Core.Mcp.Messages.Holes.Connecting;
using LouisAgent.Core.Mcp.Messages.Holes.Settings.Limits;
using LouisAgent.Core.Mcp.Messages.Holes.Settings.Servers;
using LouisAgent.Core.Mcp.Messages.Holes.Settings.Tools;

namespace LouisAgent.Core.Mcp.Messages;

/// <summary>
/// Exception texts for the servers: which setting's key is wrong and what it should be, and what went wrong as one was
/// reached. None holds a server's address.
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
        {Key} holds a user or a password, which is left out here; an address is logged and never carries one, so give a server's secret another way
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
        {Key} is {Value}, which is not above zero
        """)]
    [Holes(typeof(LimitNotPositiveHoles))]
    LimitNotPositive,

    [Description("""
        {Key} is {ListTimeout}, shorter than the connect limit of {ConnectTimeout}: a list can't finish before its connection may
        """)]
    [Holes(typeof(ListLimitShorterThanConnectHoles))]
    ListLimitShorterThanConnect,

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
        The tool {Tool} says that it failed
        """)]
    [Holes(typeof(ToolFailedHoles))]
    ToolFailed,
}
