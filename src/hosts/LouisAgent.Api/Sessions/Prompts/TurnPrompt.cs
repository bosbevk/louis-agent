using System.Globalization;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Attachments;
using LouisAgent.Composition.Messages;
using LouisAgent.SessionStream.Wire.Requests;

namespace LouisAgent.Api.Sessions.Prompts;

/// <summary>
/// The prompt for a message: our words asking the model to carry on, when the message carries on past a budget; its
/// text; then each attachment's contents (the API can't see the caller's disk), each capped at the host's length so
/// one can't fill the context; then the page the visitor is reading (<see cref="PageBlock"/>).
/// </summary>
public static class TurnPrompt
{
    /// <summary>A megabyte, as a file's size is said.</summary>
    private const int Megabyte = 1024 * 1024;

    /// <summary>
    /// The prompt for <paramref name="request"/>: its parts, a blank line between them, each cut at the host's
    /// <paramref name="limits"/>.
    /// </summary>
    public static string Of(SendMessageRequest request, ApiLimits limits)
    {
        var parts = new List<string>();
        if (request.CarryOn) parts.Add(MessageText.Format(ApiModelText.CarryOn));
        if (!string.IsNullOrWhiteSpace(request.Message)) parts.Add(request.Message);
        parts.AddRange((request.Attachments ?? []).Select(attachment => AttachmentOf(attachment, limits)));
        if (request.Page is { } page && PageBlock.Of(page, limits) is { Length: > 0 } block) parts.Add(block);
        return string.Join("\n\n", parts);
    }

    /// <summary>
    /// One attached file as a fenced block, cut at the host's length as the session keeps it, with a note when it was;
    /// a photo or a PDF as one line that names it, since its bytes are for a tool, never the conversation.
    /// </summary>
    private static string AttachmentOf(AttachmentRequest attachment, ApiLimits limits)
    {
        if (attachment.Bytes is { } bytes) return FileLineOf(attachment, bytes);

        var cut = AttachmentCut.Of(attachment.Content ?? string.Empty, limits);
        var file = new AttachmentHoles(attachment.Name, cut.Kept);
        string block = MessageText.Format(ApiModelText.Attachment, file);
        if (!cut.IsCut) return block;
        var shown = new AttachmentTruncatedHoles(Count(cut.Kept.Length), Count(cut.Whole));
        return $"{block}{MessageText.Format(ApiModelText.AttachmentTruncated, shown)}";
    }

    /// <summary>A photo or a PDF as the model reads of it: its name, its kind and its size.</summary>
    private static string FileLineOf(AttachmentRequest attachment, byte[] bytes)
    {
        var file = new AttachedFileHoles(attachment.Name, attachment.MediaType ?? "unknown", Size(bytes.Length));
        return MessageText.Format(ApiModelText.AttachedFile, file);
    }

    /// <summary>A file's size as the model reads it: <c>2 KB</c> under a megabyte, <c>1.5 MB</c> from one.</summary>
    private static string Size(int bytes) => bytes < Megabyte
        ? $"{Math.Ceiling(bytes / 1024d).ToString("N0", CultureInfo.InvariantCulture)} KB"
        : $"{(bytes / (double)Megabyte).ToString("0.0", CultureInfo.InvariantCulture)} MB";

    /// <summary>A count of characters as the model reads it: 100,000.</summary>
    private static string Count(int chars) => chars.ToString("N0", CultureInfo.InvariantCulture);
}
