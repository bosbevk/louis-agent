using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Config.Messages;
using LouisAgent.Core.Config.Messages.Holes.Audit;

namespace LouisAgent.Core.Hosting.Audit;

/// <summary>
/// A folder as the file system finds it: its full path with every link and junction on the way resolved, compared
/// as the OS compares names, so two spellings of one folder are the same folder.
/// </summary>
public sealed record ResolvedFolder
{
    /// <summary>
    /// How many times the walk may start again from a link's target before the path is taken for a loop: 40, Linux's
    /// MAXSYMLINKS.
    /// </summary>
    public const int MostLinks = 40;

    private ResolvedFolder(string fullPath) => FullPath = fullPath;

    /// <summary>The folder's full path, every link on the way resolved, with no separator at its end.</summary>
    public string FullPath { get; }

    /// <summary>
    /// The folder the path leads to; one not made yet is judged by the nearest folder that is there. A path the file
    /// system can't follow, a loop of links among them, throws an error naming why.
    /// </summary>
    public static ResolvedFolder Of(string folder)
    {
        string path = AuditFolder.FullPath(folder);
        // The walk starts again from where each link leads, so a link in a link's target is followed too, and the
        // highest link goes first, so a relative target is read from the folder that really holds it. .NET throws
        // past 40 links in one chain on Linux, but reads a failed read, such as a loop in a parent folder, as no more
        // links, so the walk counts its own starts and stops after 40.
        for (int followed = 0; FindHighestLink(path) is { } link; followed++)
        {
            if (followed == MostLinks)
            {
                var tooMany = new FolderLinksTooManyHoles(folder, MostLinks);
                throw new IOException(MessageText.Format(ConfigErrorMessage.FolderLinksTooMany, tooMany));
            }

            string leadsTo = link.ResolveLinkTarget(returnFinalTarget: true)!.FullName;
            path = AuditFolder.FullPath(Path.Join(leadsTo, Path.GetRelativePath(link.FullName, path)));
        }

        return new ResolvedFolder(path);
    }

    /// <summary>Whether this folder is the root or lies anywhere under it.</summary>
    public bool IsInside(ResolvedFolder root)
    {
        string under = Path.EndsInDirectorySeparator(root.FullPath)
            ? root.FullPath
            : $"{root.FullPath}{Path.DirectorySeparatorChar}";
        return Equals(root) || (FullPath.Length > under.Length &&
                                AuditFolder.Comparer.Equals(FullPath[..under.Length], under));
    }

    /// <summary>The same folder, its name compared as the OS compares names.</summary>
    public bool Equals(ResolvedFolder? other) =>
        other is not null && AuditFolder.Comparer.Equals(FullPath, other.FullPath);

    /// <summary>A hash that agrees with the OS's comparison of names.</summary>
    public override int GetHashCode() => AuditFolder.Comparer.GetHashCode(FullPath);

    /// <summary>Finds the first folder from the path's root down that is a link or a junction; none when it holds none.</summary>
    private static DirectoryInfo? FindHighestLink(string path)
    {
        var fromTheFolderUp = new List<DirectoryInfo>();
        for (var at = new DirectoryInfo(path); at is not null; at = at.Parent) fromTheFolderUp.Add(at);
        return Enumerable.Reverse(fromTheFolderUp).FirstOrDefault(folder => folder.LinkTarget is not null);
    }
}
