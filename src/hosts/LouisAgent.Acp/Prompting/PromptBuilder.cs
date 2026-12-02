using System.Globalization;
using System.Text.Json;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Acp.Config;
using LouisAgent.Acp.Messages;
using LouisAgent.Acp.Messages.Holes.Log.Attachments;
using LouisAgent.Acp.Messages.Holes.ModelText;
using LouisAgent.Acp.Paths;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Acp.Prompting;

/// <summary>
/// The model's prompt from the ACP content blocks: text as it is, a file Rider sent inline, and the files the person
/// attached, read from disk and cut at the host's length. The file merely open in the editor is left out.
/// </summary>
/// <param name="paths">Where a path on the person's machine is found inside the agent's mounted folders.</param>
/// <param name="limits">The ACP server's limits: how much of an attached file the model reads.</param>
internal sealed class PromptBuilder(ContainerPaths paths, AcpLimits limits)
{
    private static readonly ILogger Log = AgentLogging.For<PromptBuilder>();
    private const string Tag = "ACP";

    /// <summary>How a link to a file on the person's machine starts.</summary>
    private const string FileScheme = "file:///";

    /// <summary>
    /// Text, embedded resources (inline file contents) and files the user attached. Rider sends attachments and the
    /// file open in the editor both as resource_link; only the attached ones are read in, so the open file doesn't get
    /// pulled into every prompt.
    /// </summary>
    public string Build(JsonElement parameters)
    {
        if (!parameters.TryGetProperty("prompt", out var items) || items.ValueKind != JsonValueKind.Array)
            return string.Empty;
        return string.Join("\n\n", items.EnumerateArray().Select(PartOf).OfType<string>());
    }

    /// <summary>The active file's path, from the first file link in the prompt; none without one.</summary>
    public static string? ResourceLinkPath(JsonElement parameters)
    {
        if (!parameters.TryGetProperty("prompt", out var items) || items.ValueKind != JsonValueKind.Array) return null;
        return items.EnumerateArray()
            .Where(item => TypeOf(item) == "resource_link")
            .Select(item => StringOf(item, "uri") ?? "")
            .Where(uri => uri.StartsWith(FileScheme, StringComparison.Ordinal))
            .Select(uri => Uri.UnescapeDataString(uri[FileScheme.Length..]))
            .FirstOrDefault();
    }

    /// <summary>What one block adds to the prompt, by its type; nothing for a type the prompt doesn't use.</summary>
    private string? PartOf(JsonElement item) => TypeOf(item) switch
    {
        "text" => TextOf(item),
        "resource" => EmbeddedOf(item),
        "resource_link" when IsAttachedByUser(item) => ReadAttachedFile(item),
        _ => null,
    };

    /// <summary>A text block's words; nothing for an empty one.</summary>
    private static string? TextOf(JsonElement item) => StringOf(item, "text") is { Length: > 0 } text ? text : null;

    /// <summary>A file Rider sent inline, as an attached file named for its address.</summary>
    private static string? EmbeddedOf(JsonElement item)
    {
        if (!item.TryGetProperty("resource", out var resource)) return null;
        if (!resource.TryGetProperty("text", out var embedded) || embedded.GetString() is not { } text) return null;

        string uri = StringOf(resource, "uri") ?? "";
        var sent = new EmbeddedResourceHoles(uri, text.Length);
        Log.Log(LogLevel.Information, AcpLogMessage.EmbeddedResource, sent, tag: Tag);
        var attached = new AttachmentHoles(Path.GetFileName(uri), text);
        return MessageText.Format(AcpModelText.Attachment, attached);
    }

    /// <summary>Rider marks the file open in the editor; any other link the person attached.</summary>
    private static bool IsAttachedByUser(JsonElement resourceLink) =>
        !(StringOf(resourceLink, "description") ?? "").Contains("opened in the IDE",
            StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// An attached file read from the mounted folder that holds it; one outside them all, or one that can't be read,
    /// is reported, never guessed at.
    /// </summary>
    private string ReadAttachedFile(JsonElement resourceLink)
    {
        string uri = StringOf(resourceLink, "uri") ?? "";
        string name = StringOf(resourceLink, "name") is { Length: > 0 } given ? given : Path.GetFileName(uri);
        string? path = uri.StartsWith(FileScheme, StringComparison.Ordinal)
            ? paths.ResolveHostPath(Uri.UnescapeDataString(uri[FileScheme.Length..]))
            : null;
        if (path is null)
        {
            var missing = new AttachedFileMissingHoles(uri);
            Log.Log(LogLevel.Warning, AcpLogMessage.AttachedFileMissing, missing, tag: Tag);
            var notMounted = new AttachmentNotMountedHoles(name, uri);
            return MessageText.Format(AcpModelText.AttachmentNotMounted, notMounted);
        }

        try
        {
            string content = File.ReadAllText(path);
            var read = new AttachedFileReadHoles(name, path, content.Length);
            Log.Log(LogLevel.Information, AcpLogMessage.AttachedFileRead, read, tag: Tag);
            return Attached(name, content, path);
        }
        // Any failure to read is the model's to hear about, with its reason, rather than the turn's end.
        catch (Exception ex)
        {
            var failed = new AttachedFileReadFailedHoles(path, ex.Message);
            Log.Log(LogLevel.Warning, AcpLogMessage.AttachedFileReadFailed, failed, tag: Tag);
            var unreadable = new AttachmentUnreadableHoles(name, ex.Message);
            return MessageText.Format(AcpModelText.AttachmentUnreadable, unreadable);
        }
    }

    /// <summary>A file read from disk as the model sees it, cut at the host's length with a note when longer.</summary>
    private string Attached(string name, string content, string path)
    {
        int most = limits.AttachmentCharacters;
        if (content.Length <= most) return AttachedAt(name, content, path);

        var cut = new AttachmentTruncatedHoles(Count(most), Count(content.Length));
        return $"{AttachedAt(name, content[..most], path)}{MessageText.Format(AcpModelText.AttachmentTruncated, cut)}";
    }

    /// <summary>An attached file with the path it was read from.</summary>
    private static string AttachedAt(string name, string content, string path)
    {
        var attached = new AttachmentAtHoles(name, path, content);
        return MessageText.Format(AcpModelText.AttachmentAt, attached);
    }

    /// <summary>A count as the model reads it, with thousands marked the same everywhere.</summary>
    private static string Count(int characters) => characters.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>A block's text property, if it has one.</summary>
    private static string? StringOf(JsonElement item, string property) =>
        item.TryGetProperty(property, out var value) ? value.GetString() : null;

    /// <summary>A block's type.</summary>
    private static string? TypeOf(JsonElement item) => StringOf(item, "type");
}
