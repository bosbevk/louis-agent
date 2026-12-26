using System.Globalization;
using LouisAgent.Abstractions.Measures;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Attachments;
using LouisAgent.SessionStream.Wire.Requests;

namespace LouisAgent.Api.Sessions.Prompts;

/// <summary>
/// The prompt for a message: our words asking the model to carry on, when the message carries on past a budget; its
/// text; then each attachment's contents (the API can't see the caller's disk), each capped at the host's length so
/// one can't fill the context; then the page the visitor is reading (<see cref="PageBlock"/>).
/// </summary>
public static class TurnPrompt
{
    /// <summary>What stands between two parts of the prompt.</summary>
    internal const string BlankLine = "\n\n";

    /// <summary>
    /// The prompt for <paramref name="request"/>: its parts, a blank line between them, each cut at the host's
    /// <paramref name="limits"/>.
    /// </summary>
    public static string Of(SendMessageRequest request, ApiLimits limits)
    {
        var parts = new List<string>();
        if (request.CarryOn) parts.Add(MessageText.Format(ApiModelText.CarryOn));
        if (!string.IsNullOrWhiteSpace(request.Message)) parts.Add(request.Message);
        parts.AddRange(AttachmentsOf(request, limits));
        if (request.Page is { } page && PageBlock.Of(page, limits) is { Length: > 0 } block) parts.Add(block);
        return string.Join(BlankLine, parts);
    }

    /// <summary>
    /// Each of the message's attachments as its part of the prompt, which a visitor's message is measured by too.
    /// </summary>
    internal static IEnumerable<string> AttachmentsOf(SendMessageRequest request, ApiLimits limits) =>
        (request.Attachments ?? []).Select(attachment => AttachmentOf(attachment, limits));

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
        var file = new AttachedFileHoles(attachment.Name, attachment.MediaType ?? "unknown",
            new ByteSize(bytes.Length).About);
        return MessageText.Format(ApiModelText.AttachedFile, file);
    }

    /// <summary>A count of characters as the model reads it: 100,000.</summary>
    private static string Count(int chars) => chars.ToString("N0", CultureInfo.InvariantCulture);
}
