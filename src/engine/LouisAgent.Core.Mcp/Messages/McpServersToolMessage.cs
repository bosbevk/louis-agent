using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Calls;

namespace LouisAgent.Core.Mcp.Messages;

/// <summary>What the model reads of a server's answer where the answer isn't text: a line for each.</summary>
public enum McpServersToolMessage
{
    [Description("A link, its address left out: {Name} (kind: {Kind}, size: {Size})")]
    [Holes(typeof(LinkGivenHoles))]
    LinkGiven,

    [Description("{Bytes} bytes")]
    [Holes(typeof(LinkSizeHoles))]
    LinkSize,

    [Description("not given")]
    LinkPartNotGiven,

    [Description("A picture was left out: only text is passed on")]
    PictureLeftOut,

    [Description("A sound was left out: only text is passed on")]
    SoundLeftOut,

    [Description("A file was left out: only text is passed on")]
    FileLeftOut,

    [Description("Something of another kind was left out: only text is passed on")]
    OtherKindLeftOut,

    [Description("The tool answered with nothing")]
    NothingAnswered,
}
