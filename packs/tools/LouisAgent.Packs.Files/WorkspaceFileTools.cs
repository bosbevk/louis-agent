using System.ComponentModel;
using System.Text;
using LouisAgent.Abstractions.Guardrails.Workspace;
using LouisAgent.Abstractions.Measures;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Messages.Holes.Files;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Audit;
using LouisAgent.Packs.Files.Messages;
using LouisAgent.Packs.Files.Messages.Holes.Files;

namespace LouisAgent.Packs.Files;

/// <summary>A file's content in and out, one of the files toolset's five classes: read, write, append.</summary>
public sealed class WorkspaceFileTools
{
    /// <summary>The largest file read whole, in bytes; a bigger one would flood the context.</summary>
    internal const long LargestRead = 1024 * 1024;

    private readonly WorkspaceBoundary _boundary;
    private readonly string _root;

    /// <summary>The tools that read and write files in the workspace at this root, which no path may leave.</summary>
    public WorkspaceFileTools(string root)
    {
        _boundary = new WorkspaceBoundary(root);
        _root = _boundary.Root;
    }

    /// <summary>A text file read whole, unless it holds a secret or is too big.</summary>
    [Description(
        """
        Read the full UTF-8 text content of one file in the workspace. Reading is blocked for secret files (.env*, *.pem, *.key, *.pfx, credentials.json, private SSH keys, etc.) and for any file over 1 MB — both return an explanatory message instead of content rather than an error. Use SearchWorkspace instead when you only need to find where a term appears without reading an entire file.
        """)]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string ReadWorkspaceFile(
        [Description("Workspace-relative file path.")] [ReadableInAudit]
        string relativePath)
    {
        string path = ResolvePath(relativePath);
        if (SensitiveFiles.IsSensitive(path))
        {
            return MessageText.Format(ToolMessage.SensitiveRead);
        }

        var missing = new FileNotFoundHoles(relativePath);
        using FileStream? stream = WorkspaceRead.Open(_root, path);
        if (stream is null)
        {
            return MessageText.Format(ToolMessage.FileNotFound, missing);
        }

        if (stream.Length > LargestRead)
        {
            var tooLarge = new FileTooLargeHoles(new ByteSize(LargestRead).Text);
            return MessageText.Format(WorkspaceToolMessage.FileTooLarge, tooLarge);
        }

        using StreamReader reader = WorkspaceRead.TextOf(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Writes a whole file, making its folders, and replaces what was there.</summary>
    [Description(
        """
        Create a file or fully overwrite an existing one with the given UTF-8 content — this replaces the whole file, it does not merge or patch. Writing is blocked for secret files (.env*, *.pem, *.key, etc.), and parent directories are created automatically if missing. For a file longer than ~300 lines, write only the first chunk here and add the rest with AppendToFile in order; calling this again on the same path discards whatever was written before. Only use this to make changes requested by the user; never write outside the workspace.
        """)]
    [ToolEffect(Destructive = true, Idempotent = true, OpenWorld = false)]
    public string WriteWorkspaceFile(
        [Description("Workspace-relative file path to create or update.")] [ReadableInAudit]
        string relativePath,
        [Description("UTF-8 file contents: the whole file, or the first chunk of a large one.")]
        string content)
    {
        string path = ResolvePath(relativePath);
        if (SensitiveFiles.IsSensitive(path))
        {
            return MessageText.Format(WorkspaceToolMessage.SensitiveWrite);
        }

        string? directory = Path.GetDirectoryName(path);
        if (directory is null)
        {
            return MessageText.Format(WorkspaceToolMessage.InvalidFilePath);
        }

        Directory.CreateDirectory(directory);
        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        var written = new FileWrittenHoles(Path.GetRelativePath(_root, path), content.Length);
        return MessageText.Format(WorkspaceToolMessage.FileWritten, written);
    }

    /// <summary>
    /// Adds text to the end of a file, making it if it isn't there, so a big file is written in parts.
    /// </summary>
    [Description(
        """
        Append text to the end of an existing file, or create it if it doesn't exist yet, without touching what's already there. This is the companion to WriteWorkspaceFile for files too long to send in one call: write the first ~300-line chunk with WriteWorkspaceFile, then add further chunks in order with this tool. Writing is blocked for secret files (.env*, *.pem, *.key, etc.), the same as the other write tools.
        """)]
    [ToolEffect(Destructive = false, Idempotent = false, OpenWorld = false)]
    public string AppendToFile(
        [Description("Workspace-relative file path.")] [ReadableInAudit]
        string relativePath,
        [Description("Text content to append.")]
        string content)
    {
        string path = ResolvePath(relativePath);
        if (SensitiveFiles.IsSensitive(path))
        {
            return MessageText.Format(WorkspaceToolMessage.SensitiveAppend);
        }

        string? directory = Path.GetDirectoryName(path);
        if (directory is not null)
        {
            Directory.CreateDirectory(directory);
        }

        File.AppendAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        var appended = new FileAppendedHoles(Path.GetRelativePath(_root, path), content.Length);
        return MessageText.Format(WorkspaceToolMessage.FileAppended, appended);
    }

    /// <summary>The full path of a workspace-relative one, refused if it would leave the workspace.</summary>
    private string ResolvePath(string relativePath) => _boundary.Resolve(relativePath);
}
