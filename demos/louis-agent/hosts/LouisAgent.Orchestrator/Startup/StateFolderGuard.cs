using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Orchestrator.Messages;
using LouisAgent.Orchestrator.Messages.Holes.State;

namespace LouisAgent.Orchestrator.Startup;

/// <summary>
/// Stops the start when the runner could write the state folder, where the orchestrator writes its records as root:
/// the runner could swap a record for a link, and root would write through it.
/// </summary>
internal static class StateFolderGuard
{
    /// <summary>What <c>test -w</c> answers when the folder can't be written.</summary>
    private const int CantWrite = 1;

    /// <summary>How long the runner's check may take before it counts as no answer.</summary>
    public static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Asks the runner's check of the folder, and stops on any answer but "can't write", a failed or late check too;
    /// with no runner account there is no one else to ask.
    /// </summary>
    public static void Check(string folder, ChildAccount account, Func<string, ProcessRunner.Result> runnersCheck)
    {
        if (account.RunAs is not { } runner) return;

        var answer = runnersCheck(folder);
        if (answer is { ExitCode: CantWrite, TimedOut: false }) return;

        var writable = new StateFolderWritableHoles(folder, runner);
        throw new InvalidOperationException(MessageText.Format(OrchestratorErrorMessage.StateFolderWritable, writable));
    }

    /// <summary>
    /// Stops the start when the folder is a link or holds one anywhere, from a time the runner could write there,
    /// naming it; a link is never followed, so the walk stays inside the folder.
    /// </summary>
    public static void CheckNoLinks(string folder)
    {
        // Root writes through the folder it is handed as much as through one inside, so that is asked first; one
        // that isn't there is left to the walk, which stops the start on it.
        var root = new DirectoryInfo(folder);
        if (root.Exists && IsLink(root))
        {
            var linked = new StateFolderIsALinkHoles(folder);
            string refused = MessageText.Format(OrchestratorErrorMessage.StateFolderIsALink, linked);
            throw new InvalidOperationException(refused);
        }

        var links = FindLinks(root);
        if (links.Count == 0) return;

        var found = new StateFolderLinksHoles(folder, string.Join(", ", links));
        throw new InvalidOperationException(MessageText.Format(OrchestratorErrorMessage.StateFolderLinks, found));
    }

    /// <summary>Every link under the folder, found one folder at a time, never going into one.</summary>
    private static List<string> FindLinks(DirectoryInfo root)
    {
        var links = new List<string>();
        var folders = new Stack<DirectoryInfo>([root]);
        // One folder's entries at a time, links included, so the walk itself decides never to go into one.
        // A folder that can't be read throws rather than being passed over, since a link could lie inside unseen.
        var oneFolder = new EnumerationOptions
        {
            RecurseSubdirectories = false,
            AttributesToSkip = 0,
            IgnoreInaccessible = false
        };
        while (folders.TryPop(out var current))
        {
            foreach (var entry in current.EnumerateFileSystemInfos("*", oneFolder))
            {
                if (IsLink(entry)) links.Add(entry.FullName);
                else if (entry is DirectoryInfo inner) folders.Push(inner);
            }
        }

        return links;
    }

    /// <summary>
    /// Any reparse point is a link the walk never goes into, one .NET can't name a target for too, such as a link
    /// made inside a Linux container seen from Windows.
    /// </summary>
    internal static bool IsLink(FileSystemInfo entry) => entry.Attributes.HasFlag(FileAttributes.ReparsePoint);

    /// <summary>The runner's own <c>test -w</c> of a folder, its arguments as data.</summary>
    public static ProcessRunner.Result AskTheRunner(string folder, ChildAccount account) =>
        ProcessRunner.Run("test", ["-w", folder], "/", CheckTimeout, account);
}
