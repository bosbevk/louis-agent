using System.ComponentModel;
using System.Text;
using LouisAgent.Abstractions.Guardrails.Workspace;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Messages.Holes.Files;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Audit;
using LouisAgent.Abstractions.Tools.Listing;
using LouisAgent.Packs.Files.Messages;
using LouisAgent.Packs.Files.Messages.Holes.Directories;
using LouisAgent.Packs.Files.Messages.Holes.Files;
using LouisAgent.Packs.Files.Messages.Holes.Paths;
using LouisAgent.Packs.Files.Messages.Holes.Search;

namespace LouisAgent.Packs.Files;

/// <summary>
/// Looking around one place, one of the files toolset's five classes: a folder's entries, its tree, whether a path
/// exists, a file's details.
/// </summary>
public sealed class WorkspaceBrowseTools
{
    /// <summary>The most entries one folder's listing shows, so a huge folder can't flood the context.</summary>
    internal const int MostEntries = 200;

    /// <summary>The deepest a tree goes.</summary>
    private const int DeepestTree = 5;

    private readonly WorkspaceBoundary _boundary;
    private readonly string _root;

    /// <summary>The tools that look around the workspace at this root, which no path may leave.</summary>
    public WorkspaceBrowseTools(string root)
    {
        _boundary = new WorkspaceBoundary(root);
        _root = _boundary.Root;
    }

    /// <summary>One folder's own entries, each marked as a file or a folder, never deeper.</summary>
    [Description(
        """
        List the immediate files and directories inside one workspace folder, each entry marked [file] or [dir]. This is not recursive — it only shows one level deep, and results are capped at 200 entries with a truncation notice beyond that. Paths must be relative to the workspace root. Use FindFiles for a recursive filename-pattern search or ListDirectoryTree for a recursive visual tree; use this when you just need the contents of a single known folder.
        """)]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string ListWorkspaceFiles(
        [Description("Relative directory path to list; use '.' for the project root.")] [ReadableInAudit]
        string relativePath = ".")
    {
        string directory = ResolvePath(relativePath);
        var missing = new DirectoryNotFoundHoles(relativePath);
        if (!Directory.Exists(directory))
        {
            return MessageText.Format(WorkspaceToolMessage.DirectoryNotFound, missing);
        }

        var entries = new List<string>();
        foreach (string path in Directory.EnumerateFileSystemEntries(directory)
                     .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase))
        {
            if (WorkspaceFilter.IsExcluded(path))
            {
                continue;
            }

            entries.Add($"{(Directory.Exists(path) ? "[dir] " : "[file] ")}{Path.GetRelativePath(_root, path)}");
            if (entries.Count == MostEntries)
            {
                var cut = new ListTruncatedHoles(MostEntries);
                entries.Add(MessageText.Format(WorkspaceToolMessage.ListTruncated, cut));
                break;
            }
        }

        return entries.Count == 0
            ? MessageText.Format(WorkspaceToolMessage.DirectoryEmpty)
            : string.Join(Environment.NewLine, entries);
    }

    /// <summary>A file's size and dates, without reading what is in it.</summary>
    [Description(
        """
        Return a file's metadata — size in bytes and a human-readable unit, creation time, last-modified time, and OS attributes — without reading its content. Use ReadWorkspaceFile instead when you need what's actually inside the file. Returns an error message if the path doesn't exist.
        """)]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string GetFileInfo(
        [Description("Workspace-relative file path.")] [ReadableInAudit]
        string relativePath)
    {
        string path = ResolvePath(relativePath);
        var missing = new FileNotFoundHoles(relativePath);
        if (!File.Exists(path))
        {
            return MessageText.Format(ToolMessage.FileNotFound, missing);
        }

        var info = new FileInfo(path);
        return $"""
                Path: {Path.GetRelativePath(_root, path)}
                Size: {info.Length} bytes ({FileSizeText.Format(info.Length)})
                Created: {info.CreationTime:yyyy-MM-dd HH:mm:ss}
                Modified: {info.LastWriteTime:yyyy-MM-dd HH:mm:ss}
                Attributes: {info.Attributes}
                """;
    }

    /// <summary>A folder drawn as a tree, a few levels deep, so the model sees a project's shape at a glance.</summary>
    [Description(
        """
        Render a visual tree of a directory's structure, recursively, down to a maximum depth (1-5, default 3) — useful for getting an overview of a folder's layout at a glance. Excluded directories (.git, node_modules, bin, obj, etc.) are skipped, the same as the other listing tools. Use ListWorkspaceFiles instead for a flat, single-level listing, or FindFiles when you need the actual matching file paths rather than a visual layout.
        """)]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string ListDirectoryTree(
        [Description("Workspace-relative path; use '.' for the project root.")] [ReadableInAudit]
        string relativePath = ".",
        [Description("Maximum depth to display (1-5; default 3).")]
        int maxDepth = 3)
    {
        maxDepth = Math.Clamp(maxDepth, 1, DeepestTree);
        string path = ResolvePath(relativePath);
        var missing = new DirectoryNotFoundHoles(relativePath);
        if (!Directory.Exists(path))
        {
            return MessageText.Format(WorkspaceToolMessage.DirectoryNotFound, missing);
        }

        var tree = new DirectoryTreeHoles(Path.GetRelativePath(_root, path), maxDepth);
        var sb = new StringBuilder();
        sb.AppendLine(MessageText.Format(WorkspaceToolMessage.DirectoryTree, tree));
        sb.Append(DirectoryTree.Draw(path, maxDepth));
        return sb.ToString();
    }

    /// <summary>Whether a path is a file, a folder, or nothing at all.</summary>
    [Description(
        """
        Check whether a workspace-relative path exists and report back whether it's a file, a directory, or doesn't exist at all. This is a cheap existence check only — it returns no metadata. Use GetFileInfo instead once you know a path exists and need its size or timestamps.
        """)]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string PathExists(
        [Description("Workspace-relative path to check.")] [ReadableInAudit]
        string relativePath)
    {
        string path = ResolvePath(relativePath);
        var file = new FileExistsHoles(relativePath);
        if (File.Exists(path))
        {
            return MessageText.Format(WorkspaceToolMessage.FileExists, file);
        }

        var folder = new DirectoryExistsHoles(relativePath);
        if (Directory.Exists(path))
        {
            return MessageText.Format(WorkspaceToolMessage.DirectoryExists, folder);
        }

        var nothing = new PathDoesNotExistHoles(relativePath);
        return MessageText.Format(WorkspaceToolMessage.PathDoesNotExist, nothing);
    }

    /// <summary>The full path of a workspace-relative one, refused if it would leave the workspace.</summary>
    private string ResolvePath(string relativePath) => _boundary.Resolve(relativePath);
}
