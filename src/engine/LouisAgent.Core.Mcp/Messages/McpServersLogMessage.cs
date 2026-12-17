using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Failures;
using LouisAgent.Core.Mcp.Messages.Holes.Listing.Logged;
using LouisAgent.Core.Mcp.Messages.Holes.Words;

namespace LouisAgent.Core.Mcp.Messages;

/// <summary>
/// Log lines about the servers: one that went silent or is back, and what one says of tools nobody accepted yet. Only
/// <see cref="ServerSilentWhy"/> and <see cref="CallFailedWhy"/>, lines for a developer, may hold a server's address.
/// </summary>
public enum McpServersLogMessage
{
    [Description("The server {Server} doesn't answer, and is asked again by itself")]
    [Holes(typeof(ServerSilentHoles))]
    ServerSilent,

    [Description("The server {Server} gave no list: {Why}")]
    [Holes(typeof(ServerSilentWhyHoles))]
    ServerSilentWhy,

    [Description("The server {Server} answers")]
    [Holes(typeof(ServerAnswersHoles))]
    ServerAnswers,

    [Description("""
        {Reason}. The server says its version is {Version}, and each tool as it lists it follows
        """)]
    [Holes(typeof(ToolsRefusedHoles))]
    ToolsRefused,

    [Description("""
        The server {Server} lists {Tool}: title {Title}, second title {SecondTitle}, only reads {ReadOnly}, destroys {Destructive}, same when repeated {Idempotent}, reaches outside {OpenWorld}, takes {InputSchema}, gives {OutputSchema}, description: {Description}
        """)]
    [Holes(typeof(ToolSaidHoles))]
    ToolSaid,

    [Description("The server {Server} lists the tools its hash was set for, so new chats have them")]
    [Holes(typeof(ToolsAcceptedHoles))]
    ToolsAccepted,

    [Description("A call of {Tool} failed: {Why}")]
    [Holes(typeof(CallFailedWhyHoles))]
    CallFailedWhy,

    [Description("{Start}… ({More} more characters)")]
    [Holes(typeof(WordsCutHoles))]
    WordsCut,

    [Description("follows in {Parts} parts")]
    [Holes(typeof(FollowsInPartsHoles))]
    FollowsInParts,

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
