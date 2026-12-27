namespace LouisAgent.Accounts.Config.Folders;

/// <summary>
/// One of the folders the file system looks in on its way to another. Whoever may take something out of one of them
/// can put a folder of their own in its place, and so decide where the way ends.
/// </summary>
/// <param name="FullPath">Where the folder really lies, with no link in it.</param>
/// <param name="HoldsALink">Whether what is looked up in it is a link, which leads somewhere else.</param>
/// <seealso href="https://man7.org/linux/man-pages/man7/path_resolution.7.html">Linux: how a path is followed</seealso>
internal sealed record FolderOnTheWay(string FullPath, bool HoldsALink)
{
    /// <summary>
    /// Every folder on the way to this one, from the root down. A link adds the folder it lies in, and then those on
    /// the way to where it leads.
    /// </summary>
    public static IEnumerable<FolderOnTheWay> To(string folder)
    {
        string root = Path.GetPathRoot(folder)!;
        var ahead = new Stack<string>(NamesFromTheEnd(folder[root.Length..]));
        string at = root;
        while (ahead.TryPop(out string? name))
        {
            // Only where a link leads can still hold one: the folder's own path has none.
            if (name == "..")
            {
                at = Path.GetDirectoryName(at) ?? at;
                continue;
            }

            var next = new DirectoryInfo(Path.Join(at, name));
            string? leadsTo = next.LinkTarget;
            // Handed out before going on, so a folder that isn't safe ends the walk.
            yield return new FolderOnTheWay(at, HoldsALink: leadsTo is not null);
            if (leadsTo is null)
            {
                at = next.FullName;
                continue;
            }

            // A relative target is read from the folder the link lies in, and any other from its own root.
            string itsRoot = Path.GetPathRoot(leadsTo) ?? "";
            if (itsRoot.Length > 0) at = itsRoot;
            foreach (string further in NamesFromTheEnd(leadsTo[itsRoot.Length..])) ahead.Push(further);
        }
    }

    /// <summary>
    /// Whether everybody who writes in the folder can still take out only what is their own: Linux's sticky bit, as
    /// <c>/tmp</c> has it. A link there may be anybody's, so a folder that holds one on the way doesn't count.
    /// </summary>
    /// <seealso href="https://man7.org/linux/man-pages/man7/inode.7.html">Linux: the sticky bit of a folder</seealso>
    public bool KeepsWhatIsAnothers() =>
        !HoldsALink && !OperatingSystem.IsWindows() &&
        new DirectoryInfo(FullPath).UnixFileMode.HasFlag(UnixFileMode.StickyBit);

    /// <summary>The names in a path, the last one first, without those that stay where they are.</summary>
    private static IEnumerable<string> NamesFromTheEnd(string path) =>
        path.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries)
            .Where(name => name != ".").Reverse();
}
