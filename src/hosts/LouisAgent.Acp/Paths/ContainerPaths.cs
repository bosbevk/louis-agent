using LouisAgent.Abstractions.Logging;
using LouisAgent.Acp.Messages;
using LouisAgent.Acp.Messages.Holes.Log.Paths;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Acp.Paths;

/// <summary>
/// A Windows path from the IDE as the same file inside the container: by the mount mappings when one applies, else
/// found under a mount root by its last folders, else with its drive letter stripped. A file that isn't there is
/// none, never guessed.
/// </summary>
/// <param name="mountMappings">
/// The mappings, <c>C:\Users\you\RiderProjects=/repositories</c>, several split by commas, read when asked.
/// </param>
/// <param name="mountRoots">The roots searched when no mapping applies.</param>
internal sealed class ContainerPaths(Func<string?> mountMappings, IReadOnlyList<string> mountRoots)
{
    private static readonly ILogger Log = AgentLogging.For<ContainerPaths>();
    private const string Tag = "ACP";

    /// <summary>The roots a container mounts: the main solution, and the other repositories.</summary>
    private static readonly IReadOnlyList<string> ContainerRoots = ["/workspace", "/repositories"];

    /// <summary>How many of a path's last parts are compared to call a file the same.</summary>
    private const int PartsCompared = 3;

    /// <summary>How many of those must agree.</summary>
    private const int PartsThatMustAgree = 2;

    /// <summary>The paths for these mappings, over the roots a container mounts.</summary>
    public static ContainerPaths Of(string? mountMappings) => new(() => mountMappings, ContainerRoots);

    /// <summary>The host path itself when it exists here (local dev), else the first candidate that does.</summary>
    public string? ResolveHostPath(string hostPath)
    {
        if (File.Exists(hostPath)) return hostPath;
        return Candidates(hostPath.Replace("\\", "/")).FirstOrDefault(File.Exists);
    }

    /// <summary>Where the file may be in the container, best first.</summary>
    public List<string> Candidates(string windowsPath)
    {
        var mapped = FromMappings(windowsPath).ToList();
        if (mapped.Count > 0) return mapped;

        // No mapping applies: the mount roots, then the path without its drive letter.
        var found = mountRoots.Where(Directory.Exists).Select(root => FindFileUnder(root, windowsPath))
            .OfType<string>().Where(file => file.Length > 0).ToList();
        if (windowsPath.Length > 2 && windowsPath[1] == ':') found.Add(windowsPath[2..]);
        return found;
    }

    /// <summary>The path under each mapping whose host folder starts it, as <c>HOST=/container</c> pairs.</summary>
    private IEnumerable<string> FromMappings(string windowsPath)
    {
        string? mappings = mountMappings();
        if (string.IsNullOrWhiteSpace(mappings)) yield break;

        foreach (var parts in mappings.Split(',').Select(mapping => mapping.Trim().Split('=')))
        {
            if (parts.Length != 2) continue;
            string hostPath = parts[0].Replace("\\", "/");
            if (!windowsPath.StartsWith(hostPath, StringComparison.OrdinalIgnoreCase)) continue;

            string candidate = $"{parts[1]}{windowsPath[hostPath.Length..]}";
            var mapped = new CandidateFromMappingsHoles(candidate);
            Log.Log(LogLevel.Information, AcpLogMessage.CandidateFromMappings, mapped, tag: Tag);
            yield return candidate;
        }
    }

    /// <summary>
    /// A file named like the Windows path's under <paramref name="containerRoot"/> whose last folders match it too.
    /// </summary>
    private static string? FindFileUnder(string containerRoot, string windowsPath)
    {
        // A path with no folders can't be matched by its folders.
        if (!windowsPath.Contains('/')) return null;
        try
        {
            string[] windowsParts = windowsPath.Split('/');
            var match = Directory.EnumerateFiles(containerRoot, Path.GetFileName(windowsPath),
                    SearchOption.AllDirectories)
                .FirstOrDefault(file => LastPartsAgree(windowsParts, file.Replace("\\", "/").Split('/')));
            if (match is null) return null;

            var matching = new MatchingFileHoles(containerRoot, match);
            Log.Log(LogLevel.Information, AcpLogMessage.MatchingFile, matching, tag: Tag);
            return match;
        }
        catch (Exception)
        {
            // A root that can't be searched holds nothing for us.
            return null;
        }
    }

    /// <summary>Whether enough of the two paths' last parts are the same, without regard to case.</summary>
    private static bool LastPartsAgree(string[] windowsParts, string[] containerParts) =>
        Enumerable.Range(0, Math.Min(PartsCompared, windowsParts.Length))
            .Count(back => containerParts.Length - 1 - back >= 0 &&
                           windowsParts[^(back + 1)].Equals(containerParts[^(back + 1)],
                               StringComparison.OrdinalIgnoreCase)) >= PartsThatMustAgree;
}
