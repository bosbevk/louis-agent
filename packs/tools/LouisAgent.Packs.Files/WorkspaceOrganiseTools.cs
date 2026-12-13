using System.ComponentModel;
using LouisAgent.Abstractions.Guardrails.Workspace;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Messages.Holes.Files;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Audit;
using LouisAgent.Packs.Files.Messages;
using LouisAgent.Packs.Files.Messages.Holes.Directories;
using LouisAgent.Packs.Files.Messages.Holes.Files;
using LouisAgent.Packs.Files.Messages.Holes.Moves;
using LouisAgent.Packs.Files.Messages.Holes.Paths;

namespace LouisAgent.Packs.Files;

/// <summary>
/// The tree's shape, one of the files toolset's five classes: create a directory, delete, rename, copy.
/// </summary>
public sealed class WorkspaceOrganiseTools
{
    private readonly WorkspaceBoundary _boundary;
    private readonly string _root;

    /// <summary>The tools that shape the workspace's tree at this root, which no path may leave.</summary>
    public WorkspaceOrganiseTools(string root)
    {
        _boundary = new WorkspaceBoundary(root);
        _root = _boundary.Root;
    }

    /// <summary>Makes a folder and any it sits in; one that is already there is left as it is.</summary>
    [Description(
        "Create a new directory at the given workspace-relative path, including any missing parent directories. If the directory already exists this is a no-op that reports it already exists rather than an error. Use this before writing files into a path that may not exist yet, though WriteWorkspaceFile and AppendToFile already create missing parent directories on their own.")]
    [ToolEffect(Destructive = false, Idempotent = true, OpenWorld = false)]
    public string CreateDirectory(
        [Description("Workspace-relative directory path to create.")] [ReadableInAudit]
        string relativePath)
    {
        string path = ResolvePath(relativePath);
        var there = new DirectoryExistsAlreadyHoles(relativePath);
        if (Directory.Exists(path))
        {
            return MessageText.Format(WorkspaceToolMessage.DirectoryExistsAlready, there);
        }

        Directory.CreateDirectory(path);
        var created = new DirectoryCreatedHoles(Path.GetRelativePath(_root, path));
        return MessageText.Format(WorkspaceToolMessage.DirectoryCreated, created);
    }

    /// <summary>Deletes one file for good, unless it holds a secret.</summary>
    [Description(
        "Permanently delete a single file from the workspace — there is no undo and the file is not moved to a trash or recycle bin. Deletion is blocked for secret files (.env*, *.pem, *.key, etc.). Use DeleteDirectory instead to remove a whole directory and everything inside it.")]
    [ToolEffect(Destructive = true, Idempotent = true, OpenWorld = false)]
    public string DeleteFile(
        [Description("Workspace-relative file path to delete.")] [ReadableInAudit]
        string relativePath)
    {
        string path = ResolvePath(relativePath);
        if (SensitiveFiles.IsSensitive(path))
        {
            return MessageText.Format(WorkspaceToolMessage.SensitiveDelete);
        }

        var missing = new FileNotFoundHoles(relativePath);
        if (!File.Exists(path))
        {
            return MessageText.Format(ToolMessage.FileNotFound, missing);
        }

        File.Delete(path);
        var deleted = new FileDeletedHoles(relativePath);
        return MessageText.Format(WorkspaceToolMessage.FileDeleted, deleted);
    }

    /// <summary>Deletes a folder and all it holds for good, unless a secret is anywhere inside it.</summary>
    [Description(
        "Permanently delete a directory and everything inside it, recursively — there is no undo and no confirmation prompt. Deletion is blocked if the directory contains any secret file anywhere inside it (.env*, *.pem, *.key, etc.), the same protection DeleteFile applies to a single file. Use this only when the user has clearly asked to remove an entire folder; prefer DeleteFile for a single file so sibling files aren't lost by accident.")]
    [ToolEffect(Destructive = true, Idempotent = true, OpenWorld = false)]
    public string DeleteDirectory(
        [Description("Workspace-relative directory path to delete.")] [ReadableInAudit]
        string relativePath)
    {
        string path = ResolvePath(relativePath);
        var missing = new DirectoryNotFoundHoles(relativePath);
        if (!Directory.Exists(path))
        {
            return MessageText.Format(WorkspaceToolMessage.DirectoryNotFound, missing);
        }

        foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
        {
            if (SensitiveFiles.IsSensitive(file))
            {
                return MessageText.Format(WorkspaceToolMessage.SensitiveDirectoryDelete);
            }
        }

        Directory.Delete(path, recursive: true);
        var deleted = new DirectoryDeletedHoles(relativePath);
        return MessageText.Format(WorkspaceToolMessage.DirectoryDeleted, deleted);
    }

    /// <summary>Renames or moves a file or a folder inside the workspace, never over something already there.</summary>
    [Description(
        "Rename or move a file or directory within the workspace by resolving both the current and new path and performing the move. It fails if the destination path already exists (no overwrite) or if the source is a blocked sensitive file; missing parent directories for the destination are created automatically. Works on both files and directories — the same tool handles either.")]
    [ToolEffect(Destructive = false, Idempotent = true, OpenWorld = false)]
    public string RenameFileOrDirectory(
        [Description("Workspace-relative path of the file/directory to rename.")] [ReadableInAudit]
        string currentPath,
        [Description("New name (can be relative path with directories, e.g., 'newdir/newname.txt').")] [ReadableInAudit]
        string newPath)
    {
        string oldPath = ResolvePath(currentPath);
        string renamedPath = ResolvePath(newPath);

        if (SensitiveFiles.IsSensitive(oldPath))
        {
            return MessageText.Format(WorkspaceToolMessage.SensitiveRename);
        }

        var missing = new PathNotFoundHoles(currentPath);
        if (!File.Exists(oldPath) && !Directory.Exists(oldPath))
        {
            return MessageText.Format(WorkspaceToolMessage.PathNotFound, missing);
        }

        var taken = new DestinationExistsHoles(newPath);
        if (File.Exists(renamedPath) || Directory.Exists(renamedPath))
        {
            return MessageText.Format(WorkspaceToolMessage.DestinationExists, taken);
        }

        string? parentDir = Path.GetDirectoryName(renamedPath);
        if (parentDir is not null)
        {
            Directory.CreateDirectory(parentDir);
        }

        if (Directory.Exists(oldPath))
        {
            Directory.Move(oldPath, renamedPath);
        }
        else
        {
            File.Move(oldPath, renamedPath);
        }

        var folderRenamed = new DirectoryRenamedHoles(currentPath, newPath);
        var fileRenamed = new FileRenamedHoles(currentPath, newPath);
        return Directory.Exists(renamedPath)
            ? MessageText.Format(WorkspaceToolMessage.DirectoryRenamed, folderRenamed)
            : MessageText.Format(WorkspaceToolMessage.FileRenamed, fileRenamed);
    }

    /// <summary>Copies one file to a new place in the workspace, never over a file already there.</summary>
    [Description(
        "Copy a single file to a new workspace-relative location, creating missing parent directories for the destination automatically. It fails if the destination already exists (no overwrite) or if the source file is missing. Copying is blocked if either the source or the destination is a secret file (.env*, *.pem, *.key, etc.), the same protection the other write tools apply. This only copies files, not directories — there is no recursive directory-copy tool.")]
    [ToolEffect(Destructive = false, Idempotent = true, OpenWorld = false)]
    public string CopyFile(
        [Description("Workspace-relative path of the file to copy.")] [ReadableInAudit]
        string sourcePath,
        [Description("Workspace-relative path for the copy (can include subdirectories).")] [ReadableInAudit]
        string destinationPath)
    {
        string source = ResolvePath(sourcePath);
        string destination = ResolvePath(destinationPath);

        if (SensitiveFiles.IsSensitive(source) || SensitiveFiles.IsSensitive(destination))
        {
            return MessageText.Format(WorkspaceToolMessage.SensitiveCopy);
        }

        var missing = new SourceFileNotFoundHoles(sourcePath);
        if (!File.Exists(source))
        {
            return MessageText.Format(WorkspaceToolMessage.SourceFileNotFound, missing);
        }

        var taken = new DestinationExistsHoles(destinationPath);
        if (File.Exists(destination))
        {
            return MessageText.Format(WorkspaceToolMessage.DestinationExists, taken);
        }

        string? parentDir = Path.GetDirectoryName(destination);
        if (parentDir is not null)
        {
            Directory.CreateDirectory(parentDir);
        }

        File.Copy(source, destination);
        var copied = new FileCopiedHoles(sourcePath, destinationPath);
        return MessageText.Format(WorkspaceToolMessage.FileCopied, copied);
    }

    /// <summary>The full path of a workspace-relative one, refused if it would leave the workspace.</summary>
    private string ResolvePath(string relativePath) => _boundary.Resolve(relativePath);
}
