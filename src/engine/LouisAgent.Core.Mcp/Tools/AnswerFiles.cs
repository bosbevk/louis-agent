using LouisAgent.Abstractions.Measures;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Packs.Files;
using LouisAgent.Choices;
using LouisAgent.Core.Mcp.Links;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Links.Files;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tools;

/// <summary>
/// What a reading server's answer holds besides text and links: a picture or a file of a kind a model reads, kept as
/// the chat's file under the chat's next handle, the model reading only its name, and embedded text read as it came.
/// Anything else is left out, as it is from a server that reads no links.
/// </summary>
/// <param name="links">The chat's links of the server, which give each file kept the next handle.</param>
/// <param name="files">The chat's files, where a picture or a file is kept for a tool that reads it.</param>
internal sealed class AnswerFiles(ChatLinks links, ISessionFiles files)
{
    /// <summary>The chat's links of the server, where a link in the same answer is kept.</summary>
    public ChatLinks Links => links;

    /// <summary>An inline picture, kept when its kind is read and its bytes are that kind.</summary>
    public string LineOf(ImageContentBlock image)
    {
        var file = new ServerFile(image.MimeType, image.DecodedData);
        return LineOf(file, McpServersToolMessage.PictureLeftOut);
    }

    /// <summary>An embedded resource: its text as it came, or its blob kept as a picture is.</summary>
    public string LineOf(EmbeddedResourceBlock embedded) => embedded.Resource switch
    {
        TextResourceContents text => text.Text,
        BlobResourceContents blob => LineOf(blob),
        _ => MessageText.Format(McpServersToolMessage.FileLeftOut),
    };

    /// <summary>An embedded blob, kept as a picture is.</summary>
    private string LineOf(BlobResourceContents blob)
    {
        var file = new ServerFile(blob.MimeType, blob.DecodedData);
        return LineOf(file, McpServersToolMessage.FileLeftOut);
    }

    /// <summary>
    /// A file kept and named, or left out as it always was: alone when no model here could read it, and followed by
    /// why when the chat wouldn't keep it.
    /// </summary>
    private string LineOf(ServerFile file, McpServersToolMessage leftOut)
    {
        string leftOutLine = MessageText.Format(leftOut);
        if (file.Kind is not { } kind || !file.IsItsKind) return leftOutLine;

        var kept = new SessionFile(links.NextHandle(), kind, file.Bytes);
        if (!files.TryKeep(kept, out FileNotKept? why))
            return $"{leftOutLine}\n{LinkContents.LineOf(why ?? FileNotKept.NoFilesHere)}";

        var keptAs = new FileInAnswerKeptHoles(kept.Name, kind.Wire(), new ByteSize(kept.Bytes.Length).About);
        return MessageText.Format(McpServersToolMessage.FileInAnswerKept, keptAs);
    }
}
