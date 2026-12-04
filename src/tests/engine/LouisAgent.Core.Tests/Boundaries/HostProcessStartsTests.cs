using LouisAgent.Core.Tests.Layout.Reading;

namespace LouisAgent.Core.Tests.Boundaries;

/// <summary>
/// A host starts a process only the way the agent's children start: from <c>ProcessRunner</c>, as the account
/// <c>Agent:Scripts:RunAs</c> names and with the cleaned environment, never from a start of its own.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0141-one-process-owns-the-skills.md">ADR 0141: one process owns the skills</seealso>
public class HostProcessStartsTests
{
    /// <summary>The folders of the hosts, the sites' hosts among them, and of the packs that run inside them.</summary>
    private static readonly string[] HostRoots =
        ["src/hosts", "src/site", "packs/tools", "demos/louis-agent/hosts", "demos/starter/hosts"];

    /// <summary>
    /// No file of a host makes its own process start, so none can forget the account or the environment.
    /// </summary>
    [Test]
    public void NoHost_BuildsAProcessStartOfItsOwn()
    {
        var found = HostRoots.Select(root => Path.Combine(TestPaths.RepoRoot, root))
            .Where(Directory.Exists)
            .SelectMany(root => Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") &&
                           !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Select(file => CodeFile.Parse(File.ReadAllText(file), Path.GetRelativePath(TestPaths.RepoRoot, file)))
            .Where(code => code.BuildsAProcessStart)
            .Select(code => code.Where)
            .ToList();

        string files = string.Join("\n", found);
        Assert.That(found, Is.Empty,
            $"Starts a process of its own; start it from ProcessRunner.CreateStartInfo or ProcessRunner.Run:\n{files}");
    }
}
