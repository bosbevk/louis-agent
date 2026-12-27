using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Settings;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Config.Messages;
using LouisAgent.Core.Config.Messages.Holes.Audit;

namespace LouisAgent.Core.Hosting.Audit;

/// <summary>
/// A folder held against the agent's workspace, both followed through every link on the way, so a host can refuse one
/// the agent's file tools reach. The audit record's folder and the sign-in keys' are held to it, each host part with
/// its own words for a refusal.
/// </summary>
internal sealed record WorkspaceComparison
{
    /// <summary>Whether the folder is the workspace or lies anywhere under it.</summary>
    public required bool IsInside { get; init; }

    /// <summary>Where the folder leads, in words that follow its name; empty when no link sends it elsewhere.</summary>
    public required string FolderLeadsTo { get; init; }

    /// <summary>Where the workspace leads, in the same words; empty when no link sends it elsewhere.</summary>
    public required string WorkspaceLeadsTo { get; init; }

    /// <summary>
    /// Compares the two, or gives none when no workspace is named and there is nothing to compare with. A path the
    /// file system can't follow throws what the caller makes of it, so the comparison is never skipped.
    /// </summary>
    public static WorkspaceComparison? Of(string folder, string workspaceRoot,
        Func<string, Exception, InvalidOperationException> notFollowed)
    {
        if (SettingText.Given(workspaceRoot) is null) return null;

        ResolvedFolder resolved = Follow(folder, notFollowed);
        ResolvedFolder workspace = Follow(workspaceRoot, notFollowed);
        return new WorkspaceComparison
        {
            IsInside = resolved.IsInside(workspace),
            FolderLeadsTo = SayWhereItLeads(folder, resolved),
            WorkspaceLeadsTo = SayWhereItLeads(workspaceRoot, workspace)
        };
    }

    /// <summary>
    /// Says where a folder as it was given leads, only when a link sends it somewhere else, so a plain path is named
    /// once.
    /// </summary>
    private static string SayWhereItLeads(string given, ResolvedFolder resolved)
    {
        if (AuditFolder.Comparer.Equals(given, resolved.FullPath)) return "";

        var leadsTo = new FolderLeadsToHoles(resolved.FullPath);
        return MessageText.Format(ConfigErrorMessage.FolderLeadsTo, leadsTo);
    }

    /// <summary>Follows a folder through its links, or throws what the caller makes of the error.</summary>
    private static ResolvedFolder Follow(string folder, Func<string, Exception, InvalidOperationException> notFollowed)
    {
        try
        {
            return ResolvedFolder.Of(folder);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
                                          or NotSupportedException)
        {
            throw notFollowed(folder, error);
        }
    }
}
