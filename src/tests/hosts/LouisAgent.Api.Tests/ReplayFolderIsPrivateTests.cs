namespace LouisAgent.Api.Tests;

/// <summary>
/// The saved web pages are private: outside the setting itself and the store's factory, no .cs or .razor file names
/// the replay folder, so nothing can serve it. What the API needs to know is <c>AgentOptions.KeepsRecordings</c>.
/// </summary>
public class ReplayFolderIsPrivateTests
{
    /// <summary>The setting that says where the replay folder is.</summary>
    private const string Setting = "ReplayDirectory";

    /// <summary>Where the framework's, the demos' and the packs' code is.</summary>
    private static readonly string[] Scanned = ["src", "demos", "packs"];

    /// <summary>The files that may name it: the setting, and the store that opens the folder.</summary>
    private static readonly string[] MayName =
    [
        "src/engine/LouisAgent.Core/Config/AgentOptions.cs",
        "src/engine/LouisAgent.Core/Sessions/Replay/Store/ReplayStore.cs",
    ];

    /// <summary>No other file names the replay folder.</summary>
    [Test]
    public void OnlyTheSettingAndTheStoreNameTheReplayFolder()
    {
        var naming = Scanned.SelectMany(Files)
            .Where(f => File.ReadAllText(f).Contains(Setting, StringComparison.Ordinal))
            .Select(Relative).Except(MayName).Order().ToList();

        string listed = string.Join("\n  ", naming);
        Assert.That(naming, Is.Empty,
            $"""
             Only the store opens the replay folder, so no endpoint can serve it.
             Use AgentOptions.KeepsRecordings to ask whether one is kept:
               {listed}
             """);
    }

    /// <summary>Each file the list allows is still there and still names it, so the list can't go stale.</summary>
    [Test]
    public void TheFilesThatMayNameIt_StillExist_AndDo() =>
        Assert.That(
            MayName.Select(f =>
                File.Exists(Path.Combine(TestPaths.RepoRoot, f)) &&
                File.ReadAllText(Path.Combine(TestPaths.RepoRoot, f)).Contains(Setting, StringComparison.Ordinal)),
            Is.All.True, "the allowed list names a file that moved, or that no longer holds the setting: update it");

    /// <summary>
    /// The code files under a folder, tests and build output left out; a folder that isn't there fails.
    /// </summary>
    private static IEnumerable<string> Files(string folder)
    {
        string dir = Path.Combine(TestPaths.RepoRoot, folder);
        Assert.That(Directory.Exists(dir), Is.True,
            $"No folder {folder}: it was moved or renamed, so update this test's list.");
        return Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".cs") || f.EndsWith(".razor"))
                        && !TestPaths.InTestProject(Relative(f))
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));
    }

    /// <summary>A file's path from the repository's root, with forward slashes.</summary>
    private static string Relative(string file) => Path.GetRelativePath(TestPaths.RepoRoot, file).Replace('\\', '/');
}
