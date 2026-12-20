using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Calls;
using LouisAgent.Core.Mcp.Messages.Holes.Failures;
using LouisAgent.Core.Mcp.Messages.Holes.Links;

namespace LouisAgent.Core.Mcp.Messages;

/// <summary>
/// What the model reads of a call in our own words: a line for what isn't text in an answer, and how a call that gave
/// no result ended. None holds a server's address.
/// </summary>
public enum McpServersToolMessage
{
    [Description("A link, its address left out: {Name} (kind: {Kind}, size: {Size})")]
    [Holes(typeof(LinkGivenHoles))]
    LinkGiven,

    [Description("""
        A link, its address left out: {Name} (kind: {Kind}, size: {Size}). To read it, give {Reader} the handle {Handle}.
        """)]
    [Holes(typeof(LinkGivenToReadHoles))]
    LinkGivenToRead,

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

    [Description("""
        {Tool} says that it failed:
        {Said}
        """)]
    [Holes(typeof(ToolFailedHoles))]
    ToolFailed,

    [Description("""
        {Tool} was NOT run: its server couldn't be reached, so nothing was done. Tell the person.
        """)]
    [Holes(typeof(ToolNotRunHoles))]
    ToolNotRun,

    [Description("""
        {Tool} was NOT run: its server's tools are no longer the ones a person accepted, so the call wasn't sent and nothing was done. Don't make it again; tell the person.
        """)]
    [Holes(typeof(ToolNoLongerAcceptedHoles))]
    ToolNoLongerAccepted,

    [Description("""
        The call to {Tool} gave no result, so it may or may not have run. Check what it did before making the call again, and tell the person.
        """)]
    [Holes(typeof(ToolMayHaveRunHoles))]
    ToolMayHaveRun,
}
