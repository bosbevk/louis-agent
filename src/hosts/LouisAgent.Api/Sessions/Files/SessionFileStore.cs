using System.Globalization;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Files;
using LouisAgent.Choices;
using LouisAgent.Composition.Messages;
using LouisAgent.Composition.Packs.Files;
using LouisAgent.Composition.Web.Fetching;
using LouisAgent.SessionStream.Wire.Requests;

namespace LouisAgent.Api.Sessions.Files;

/// <summary>
/// The photos and PDFs a chat was sent, kept by name for a tool to read. It checks a message's files before it keeps
/// any: each must be a kind a model reads and within the host's file size, and the chat keeps no more than the host's
/// total. A file is kept in memory with the chat, as its history is, and never written to a log or to disk.
/// </summary>
/// <remarks>
/// The checks live here, on the type that keeps the files (ADR 0123), so the session's message handler asks one
/// question and stays within its size. The same name again replaces the file it had, as a text attachment does. A
/// lock holds the check and the keep together, so two messages at once can't both slip under the limit.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
/// <param name="limits">The API's limits: a file's size and a chat's total.</param>
internal sealed class SessionFileStore(ApiLimits limits) : ISessionFiles
{
    /// <summary>A megabyte, as a refusal says a file's size.</summary>
    private const double Megabyte = 1024 * 1024;

    private readonly Dictionary<string, SessionFile> _files = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Checks the files among a message's attachments and keeps them all, or keeps none and says why. A text
    /// attachment is not a file, and is left alone.
    /// </summary>
    public bool TryKeep(IReadOnlyList<AttachmentRequest> attachments, out string refusal)
    {
        var incoming = new List<SessionFile>();
        foreach (var attachment in attachments.Where(attachment => attachment.Bytes is not null))
        {
            if (!TryRead(attachment, out var file, out refusal)) return false;
            incoming.Add(file);
        }

        lock (_files)
        {
            // What the chat would hold: what it keeps that this message doesn't replace, then each new file in turn.
            long total = _files.Values.Where(kept => !incoming.Any(file => SameName(file, kept)))
                .Sum(kept => (long)kept.Bytes.Length);
            foreach (var file in incoming)
            {
                total += file.Bytes.Length;
                if (total <= limits.ChatFileBytes) continue;
                var full = new SessionFilesFullHoles(file.Name, Megabytes(total),
                    new ByteSize(limits.ChatFileBytes).Text);
                refusal = MessageText.Format(ApiUserText.SessionFilesFull, full);
                return false;
            }

            foreach (var file in incoming) _files[file.Name] = file;
        }

        refusal = string.Empty;
        return true;
    }

    /// <inheritdoc/>
    public SessionFile? Find(string name)
    {
        lock (_files) return _files.GetValueOrDefault(name);
    }

    /// <inheritdoc/>
    public void Forget(string name)
    {
        lock (_files) _files.Remove(name);
    }

    /// <summary>Reads one attachment as a file, or says why it isn't one a model can read or is too large.</summary>
    private bool TryRead(AttachmentRequest attachment, out SessionFile file, out string refusal)
    {
        file = null!;
        refusal = string.Empty;
        byte[] bytes = attachment.Bytes!;

        // A kind the one parser doesn't know, or none at all, is not a file a model reads.
        if (!SettingChoice.TryParse(attachment.MediaType, out FileMediaType? kind) || kind is not { } known)
        {
            var unknown = new UnknownFileKindHoles(attachment.Name, attachment.MediaType ?? "none",
                string.Join(", ", SettingChoice.Names<FileMediaType>()));
            refusal = MessageText.Format(ApiUserText.UnknownFileKind, unknown);
            return false;
        }

        if (bytes.Length > limits.FileBytes)
        {
            var tooLarge = new SessionFileTooLargeHoles(attachment.Name, Megabytes(bytes.Length),
                new ByteSize(limits.FileBytes).Text);
            refusal = MessageText.Format(ApiUserText.SessionFileTooLarge, tooLarge);
            return false;
        }

        file = new SessionFile(attachment.Name, known, bytes);
        return true;
    }

    /// <summary>Whether two files go by the same name, the case ignored, as the store keeps them.</summary>
    private static bool SameName(SessionFile one, SessionFile other) =>
        string.Equals(one.Name, other.Name, StringComparison.OrdinalIgnoreCase);

    /// <summary>A size in megabytes to one place, as a refusal says it: <c>10.0</c>.</summary>
    private static string Megabytes(long bytes) =>
        (bytes / Megabyte).ToString("0.0", CultureInfo.InvariantCulture);
}
