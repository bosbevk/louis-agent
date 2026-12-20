using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Calls;
using LouisAgent.Core.Mcp.Messages.Holes.Failures;
using LouisAgent.Core.Mcp.Messages.Holes.Links;
using LouisAgent.Core.Mcp.Messages.Holes.Links.Contents;
using LouisAgent.Core.Mcp.Messages.Holes.Links.Files;
using LouisAgent.Core.Mcp.Messages.Holes.Links.Reader;

namespace LouisAgent.Core.Mcp.Messages;

/// <summary>
/// What the model reads of a call in our own words: a line for what isn't text in an answer, how a call that gave no
/// result ended, and the link reader's own description and what its reads gave. None holds a server's address.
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

    [Description("""
        Reads what a link from one of {Server}'s tools points to, by the handle that link's line gave, such as {Example}. Use it when an answer from {Server} gave a link with a handle and you need what is behind it: a text, a picture (an image) or a PDF. A text comes back in the answer. A picture or a PDF is kept as a file of this chat and the answer gives the file's name, which you hand to a tool that reads pictures or files; the picture itself never comes back here. It reads only from {Server}, only a link that {Server}'s tools gave in this chat, and changes nothing there. A handle reads for {LastFor}, and only while it is among the newest {Kept} links {Server}'s tools gave in this chat; after that, call the tool that gave the link again. Only text and these kinds are read: {Kinds}; a sound or any other kind is refused.
        """)]
    [Holes(typeof(LinkReaderDescriptionHoles))]
    LinkReaderDescription,

    [Description("""
        The link's handle, exactly as the link's line gave it, such as {Example}. Never an address.
        """)]
    [Holes(typeof(LinkHandleDescriptionHoles))]
    LinkHandleDescription,

    [Description("""
        The text {Handle} links to (kind: {Kind}):
        {Text}
        """)]
    [Holes(typeof(LinkTextReadHoles))]
    LinkTextRead,

    [Description("""
        {Handle} is kept as the file {File} in this chat: {Kind}, {Size}. What it holds isn't in this answer, and you can't see it yourself: hand the name {File} to a tool that reads pictures or files. Without such a tool, tell the person you can't look at it.
        """)]
    [Holes(typeof(LinkKeptAsFileHoles))]
    LinkKeptAsFile,

    [Description("""
        {Tool} was NOT run: no link with that handle can be read in this chat now, so nothing was asked of {Server}. A handle reads only in the chat that got it, for {LastFor}, and while it is among the newest {Kept} links {Server}'s tools gave here. To read it again, call the tool that gave the link for a new handle; what it gives now may differ from before.
        """)]
    [Holes(typeof(LinkNotInThisChatHoles))]
    LinkNotInThisChat,

    [Description("""
        {Tool} read nothing: {Server} no longer has what that link pointed to. To see it now, call the tool that gave the link again for a new handle; what it gives now may differ from before.
        """)]
    [Holes(typeof(LinkNoLongerThereHoles))]
    LinkNoLongerThere,

    [Description("""
        {Handle} is {Kind}, which isn't read: only text and these kinds are, {Kinds}. Nothing was kept; tell the person if they need it.
        """)]
    [Holes(typeof(LinkKindRefusedHoles))]
    LinkKindRefused,

    [Description("""
        {Handle} was refused: {Server} called it {Kind}, but its bytes aren't one, so nothing was kept and no tool may read it. Tell the person.
        """)]
    [Holes(typeof(LinkBytesNotItsKindHoles))]
    LinkBytesNotItsKind,

    [Description("""
        {Server} gave nothing for {Handle}: its answer held no text and no file.
        """)]
    [Holes(typeof(LinkHeldNothingHoles))]
    LinkHeldNothing,

    [Description("""
        It wasn't kept: this host keeps no files, so a picture or a file a server gives can't be read here, though a text can. Tell the person if they need it.
        """)]
    FilesNotKeptHere,

    [Description("""
        It wasn't kept: it is {Size}, more than the {Limit} one file may be here. Tell the person.
        """)]
    [Holes(typeof(FileTooLargeToKeepHoles))]
    FileTooLargeToKeep,

    [Description("""
        It wasn't kept: with it, this chat's files would come to {Total}, more than the {Limit} a chat may keep; the files already kept stay. Tell the person.
        """)]
    [Holes(typeof(ChatFilesFullHoles))]
    ChatFilesFull,

    [Description("""
        {Tool} gave no result, so nothing was read: {Why}. A read changes nothing, so it may be made once more if that could help; if it fails again, tell the person.
        """)]
    [Holes(typeof(LinkReadFailedHoles))]
    LinkReadFailed,

    [Description("""
        {Tool} gave no result and the cause isn't known, so nothing was read. A read changes nothing, so it may be made once more if that could help; if it fails again, tell the person.
        """)]
    [Holes(typeof(LinkReadFailedOtherwiseHoles))]
    LinkReadFailedOtherwise,

    [Description("""
        A file in the answer is kept as {File} in this chat: {Kind}, {Size}. What it holds isn't in this answer, and you can't see it yourself: hand the name {File} to a tool that reads pictures or files. Without such a tool, tell the person you can't look at it.
        """)]
    [Holes(typeof(FileInAnswerKeptHoles))]
    FileInAnswerKept,
}
