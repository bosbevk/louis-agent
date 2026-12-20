using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Failures;
using LouisAgent.Core.Mcp.Messages.Holes.Listing.Checks;
using LouisAgent.Core.Mcp.Messages.Holes.Listing.Logged;
using LouisAgent.Core.Mcp.Messages.Holes.Words;

namespace LouisAgent.Core.Mcp.Messages;

/// <summary>
/// Log lines about the servers, each with one text of a server's at most, at its end, so it can't pass for words of
/// ours. Only <see cref="ServerSilentWhy"/> and <see cref="CallFailedWhy"/>, for a developer, may hold an address.
/// </summary>
public enum McpServersLogMessage
{
    [Description("The server {Server} doesn't answer, and is asked again by itself")]
    [Holes(typeof(ServerSilentHoles))]
    ServerSilent,

    [Description("The server {Server} gave no list, and is asked again by itself: {Ending}")]
    [Holes(typeof(ServerStoppedByACheckHoles))]
    ServerStoppedByACheck,

    [Description("The server {Server} gave no list: {Why}")]
    [Holes(typeof(ServerSilentWhyHoles))]
    ServerSilentWhy,

    [Description("The server {Server} answers")]
    [Holes(typeof(ServerAnswersHoles))]
    ServerAnswers,

    [Description("""
        {Reason}. What the server says of each named tool it lists once follows, and it gives itself the version {Version}
        """)]
    [Holes(typeof(ToolsRefusedHoles))]
    ToolsRefused,

    [Description("""
        The server {Server} lists {Tool}: only reads {ReadOnly}, destroys {Destructive}, same when repeated {Idempotent}, reaches outside {OpenWorld}. What it says in its own words follows
        """)]
    [Holes(typeof(ToolSaidHoles))]
    ToolSaid,

    [Description("""
        The server {Server} lists the tools its hash was set for, so new chats have them and an open chat's calls go out again
        """)]
    [Holes(typeof(ToolsAcceptedHoles))]
    ToolsAccepted,

    [Description("A call of {Tool} failed: {Why}")]
    [Holes(typeof(CallFailedWhyHoles))]
    CallFailedWhy,

    [Description("{Start}… ({More} more characters)")]
    [Holes(typeof(WordsCutHoles))]
    WordsCut,

    [Description("The server {Server} lists {Tool}, {Text}, part {Part} of {Parts}: {Words}")]
    [Holes(typeof(ToolSaidPartHoles))]
    ToolSaidPart,

    [Description("not given")]
    NotGiven,

    [Description("blank")]
    Blank,

    [Description("yes")]
    Yes,

    [Description("no")]
    No,
}
