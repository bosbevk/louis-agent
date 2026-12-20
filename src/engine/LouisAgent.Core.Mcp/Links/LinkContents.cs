using LouisAgent.Abstractions.Measures;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Packs.Files;
using LouisAgent.Choices;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Links.Contents;
using LouisAgent.Core.Mcp.Messages.Holes.Links.Files;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Links;

/// <summary>
/// What one read of a link gives the model, a line for each thing the answer holds: a text as it came, a picture or a
/// PDF kept as the chat's file and named, and any other kind refused, naming it. The bytes of a file never reach it.
/// </summary>
/// <param name="link">The link read, whose handle the first file kept is named by.</param>
/// <param name="links">The chat's links of the server, which give each further file a handle of its own.</param>
/// <param name="files">The chat's files, where a picture or a PDF is kept for a tool that reads it.</param>
internal sealed class LinkContents(ServerLink link, ChatLinks links, ISessionFiles files)
{
    /// <summary>Whether the link's handle names a file already, so the next file takes a handle of its own.</summary>
    private bool _isHandleTaken;

    /// <summary>The lines of the answer, or that it held nothing, never its bytes or the link's address.</summary>
    public string WordsOf(ReadResourceResult answer)
    {
        List<string> lines = [.. answer.Contents.Select(LineOf).OfType<string>()];
        if (lines.Count > 0) return string.Join('\n', lines);

        var nothing = new LinkHeldNothingHoles(links.Server, link.Handle);
        return MessageText.Format(McpServersToolMessage.LinkHeldNothing, nothing);
    }

    /// <summary>Why the chat wouldn't keep a file, for the model to tell the person.</summary>
    public static string LineOf(FileNotKept why) => why.Reason switch
    {
        FileNotKeptReason.TooLarge => TooLarge(why),
        FileNotKeptReason.ChatFull => ChatFull(why),
        _ => MessageText.Format(McpServersToolMessage.FilesNotKeptHere),
    };

    /// <summary>A file larger than one may be here, both sizes named.</summary>
    private static string TooLarge(FileNotKept why)
    {
        var tooLarge = new FileTooLargeToKeepHoles(new ByteSize(why.Bytes).About, new ByteSize(why.Limit).Text);
        return MessageText.Format(McpServersToolMessage.FileTooLargeToKeep, tooLarge);
    }

    /// <summary>A file that would take the chat's files past what a chat may keep, both totals named.</summary>
    private static string ChatFull(FileNotKept why)
    {
        var full = new ChatFilesFullHoles(new ByteSize(why.Bytes).About, new ByteSize(why.Limit).Text);
        return MessageText.Format(McpServersToolMessage.ChatFilesFull, full);
    }

    /// <summary>One thing the answer holds as a line, or nothing when it holds nothing.</summary>
    private string? LineOf(ResourceContents contents) => contents switch
    {
        TextResourceContents { Text.Length: 0 } => null,
        TextResourceContents text => TextLineOf(text),
        BlobResourceContents blob => BlobLineOf(blob),
        _ => KindRefused(contents.MimeType),
    };

    /// <summary>A blob as the file it claims to be.</summary>
    private string? BlobLineOf(BlobResourceContents blob)
    {
        var file = new ServerFile(blob.MimeType, blob.DecodedData);
        return FileLineOf(file);
    }

    /// <summary>A text as it came, with the kind the server named.</summary>
    private string TextLineOf(TextResourceContents text)
    {
        var read = new LinkTextReadHoles(link.Handle, ServerWords.PartOf(text.MimeType), text.Text);
        return MessageText.Format(McpServersToolMessage.LinkTextRead, read);
    }

    /// <summary>
    /// A file kept and named once its kind is one a model reads and its bytes are that kind; refused, naming what was
    /// wrong, otherwise.
    /// </summary>
    private string? FileLineOf(ServerFile file)
    {
        if (file.IsEmpty) return null;
        if (file.Kind is not { } kind) return KindRefused(file.Said);
        if (!file.IsItsKind) return BytesNotItsKind(kind);

        var kept = new SessionFile(NextName(), kind, file.Bytes);
        if (!files.TryKeep(kept, out FileNotKept? why)) return LineOf(why ?? FileNotKept.NoFilesHere);

        var keptAs =
            new LinkKeptAsFileHoles(link.Handle, kept.Name, kind.Wire(), new ByteSize(kept.Bytes.Length).About);
        return MessageText.Format(McpServersToolMessage.LinkKeptAsFile, keptAs);
    }

    /// <summary>The link's handle for the first file, and a handle of its own for each one after it.</summary>
    private string NextName()
    {
        if (_isHandleTaken) return links.NextHandle();

        _isHandleTaken = true;
        return link.Handle;
    }

    /// <summary>A kind no model here reads, named in the server's words.</summary>
    private string KindRefused(string? said)
    {
        var refused = new LinkKindRefusedHoles(link.Handle, ServerWords.PartOf(said), ServerFile.KindsRead);
        return MessageText.Format(McpServersToolMessage.LinkKindRefused, refused);
    }

    /// <summary>Bytes that aren't the kind the server called them.</summary>
    private string BytesNotItsKind(FileMediaType kind)
    {
        var notItsKind = new LinkBytesNotItsKindHoles(link.Handle, links.Server, kind.Wire());
        return MessageText.Format(McpServersToolMessage.LinkBytesNotItsKind, notItsKind);
    }
}
