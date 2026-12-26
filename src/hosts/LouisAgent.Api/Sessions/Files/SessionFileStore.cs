using LouisAgent.Abstractions.Measures;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Packs.Files;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Files;
using LouisAgent.Choices;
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
    private readonly Dictionary<string, SessionFile> _files = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Checks a message's attachments and keeps the files among them all, or keeps none and says why. A text attachment
    /// is not a file: it needs a name, as every attachment does, and is otherwise left alone.
    /// </summary>
    public bool TryKeep(IReadOnlyList<AttachmentRequest> attachments, out string refusal)
    {
        // Whatever is attached is kept by its name, so one that came without any is refused.
        if (attachments.Any(attachment => attachment.Name is null))
        {
            refusal = MessageText.Format(ApiUserText.AttachmentUnnamed);
            return false;
        }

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
                if (WouldFill(total) is not { } overTotal) continue;
                var full = new SessionFilesFullHoles(file.Name, new ByteSize(overTotal.Bytes).About,
                    new ByteSize(overTotal.Limit).Text);
                refusal = MessageText.Format(ApiUserText.SessionFilesFull, full);
                return false;
            }

            foreach (var file in incoming) _files[file.Name] = file;
        }

        refusal = string.Empty;
        return true;
    }

    /// <inheritdoc/>
    public bool TryKeep(SessionFile file, out FileNotKept? why)
    {
        why = TooLarge(file.Bytes.Length);
        if (why is not null) return false;

        lock (_files)
        {
            // What the chat would hold with this file: what it keeps under other names, plus this one.
            long total = _files.Values.Where(kept => !SameName(file, kept)).Sum(kept => (long)kept.Bytes.Length)
                         + file.Bytes.Length;
            why = WouldFill(total);
            if (why is not null) return false;

            _files[file.Name] = file;
        }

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

        if (TooLarge(bytes.Length) is { } over)
        {
            var tooLarge = new SessionFileTooLargeHoles(attachment.Name, new ByteSize(over.Bytes).About,
                new ByteSize(over.Limit).Text);
            refusal = MessageText.Format(ApiUserText.SessionFileTooLarge, tooLarge);
            return false;
        }

        file = new SessionFile(attachment.Name, known, bytes);
        return true;
    }

    /// <summary>The refusal for a file of this size when it is over the host's file size, else none.</summary>
    private FileNotKept? TooLarge(long bytes) =>
        bytes > limits.FileBytes ? new FileNotKept(FileNotKeptReason.TooLarge, bytes, limits.FileBytes) : null;

    /// <summary>The refusal for a chat whose files would come to this total when it is over the host's, else none.</summary>
    private FileNotKept? WouldFill(long total) =>
        total > limits.ChatFileBytes ? new FileNotKept(FileNotKeptReason.ChatFull, total, limits.ChatFileBytes) : null;

    /// <summary>Whether two files go by the same name, the case ignored, as the store keeps them.</summary>
    private static bool SameName(SessionFile one, SessionFile other) =>
        string.Equals(one.Name, other.Name, StringComparison.OrdinalIgnoreCase);
}
