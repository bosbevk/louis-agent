using LouisAgent.Abstractions.Guardrails.Messages;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Abstractions.Guardrails.Workspace;

/// <summary>
/// Keeps paths inside the workspace: relative only, never above the root, never through a symbolic link. The agent's
/// file tools, its script and dotnet tools, and the API's workspace and git endpoints resolve every path through it.
/// </summary>
public sealed class WorkspaceBoundary
{
    /// <summary>The boundary of the workspace at this folder, which must be named.</summary>
    public WorkspaceBoundary(string root)
    {
        if (string.IsNullOrWhiteSpace(root))
            throw new ArgumentException(MessageText.Format(GuardrailErrorMessage.WorkspaceRootEmpty), nameof(root));

        Root = Path.GetFullPath(root);
    }

    /// <summary>The workspace root, as a full path.</summary>
    public string Root { get; }

    /// <summary>The full path of a workspace-relative one; a path that would leave the workspace throws.</summary>
    public string Resolve(string relativePath) =>
        Refusal(relativePath, out string fullPath) is { } refusal
            ? throw new ArgumentException(refusal, nameof(relativePath))
            : fullPath;

    /// <summary>
    /// The full path of a workspace-relative one, or the words that refuse it, for a tool that answers in text.
    /// </summary>
    public bool TryResolve(string relativePath, out string fullPath, out string refusal)
    {
        refusal = Refusal(relativePath, out fullPath) ?? "";
        return refusal.Length == 0;
    }

    /// <summary>Why the path can't be used, or none, with its full path when it can.</summary>
    private string? Refusal(string relativePath, out string fullPath)
    {
        fullPath = "";
        if (Path.IsPathRooted(relativePath)) return MessageText.Format(GuardrailToolMessage.PathNotRelative);

        string full = Path.GetFullPath(Path.Combine(Root, relativePath));
        if (IsOutside(full)) return MessageText.Format(GuardrailToolMessage.PathOutsideWorkspace);
        if (PassesThroughSymbolicLink(full)) return MessageText.Format(GuardrailToolMessage.PathThroughSymbolicLink);

        fullPath = full;
        return null;
    }

    /// <summary>Whether the full path lies outside the root: above it, or on another drive.</summary>
    private bool IsOutside(string fullPath)
    {
        string relativeToRoot = Path.GetRelativePath(Root, fullPath);
        return relativeToRoot == ".." ||
               relativeToRoot.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ||
               Path.IsPathRooted(relativeToRoot);
    }

    /// <summary>Whether any folder or file on the way from the root to the path is a symbolic link.</summary>
    private bool PassesThroughSymbolicLink(string fullPath)
    {
        for (string? current = fullPath;
             current is not null && !current.Equals(Root, StringComparison.OrdinalIgnoreCase);
             current = Path.GetDirectoryName(current))
        {
            bool exists = Directory.Exists(current) || File.Exists(current);
            if (exists && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return true;
        }

        return false;
    }
}
