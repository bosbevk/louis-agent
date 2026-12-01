using System.Text.RegularExpressions;

namespace LouisAgent.Api.Tests;

/// <summary>
/// The saved web pages are private, no endpoint serving their folder: only the store opens the replay folder, so
/// nothing can serve it. A source test, as <c>PortalReadsNoScoreKeyTests</c> is: outside the setting's own class, its
/// finishing step and the store's factory method, no .cs or .razor file under core, the hosts, the identities or the
/// packs names it. What the API needs to know is <c>AgentOptions.KeepsRecordings</c>, not where. A scanned folder
/// that isn't there fails, rather than passing empty.
/// </summary>
public class ReplayFolderIsPrivateTests
{
    private static readonly Regex Names = new("ReplayDirectory|REPLAY_DIRECTORY", RegexOptions.CultureInvariant);

    private static readonly string[] Scanned = ["src", "demos", "packs"];

    private static readonly string[] MayName =
    [
        "src/engine/LouisAgent.Core/Config/AgentOptions.cs",
        "src/engine/LouisAgent.Core/Config/Settings/Agent/AgentOptionsDefaults.cs",
        "src/engine/LouisAgent.Core/Sessions/Replay/Store/ReplayStore.cs",
    ];

    [Test]
    public void OnlyTheSettingAndTheStoreNameTheReplayFolder()
    {
        var naming = Scanned.SelectMany(Files).Where(f => Names.IsMatch(File.ReadAllText(f))).Select(Relative)
            .Except(MayName).Order().ToList();

        string listed = string.Join("\n  ", naming);
        Assert.That(naming, Is.Empty,
            $"""
             Only the store opens the replay folder, so no endpoint can serve it.
             Use AgentOptions.KeepsRecordings to ask whether one is kept:
               {listed}
             """);
    }

    [Test]
    public void TheFilesThatMayNameIt_StillExist_AndDo() =>
        Assert.That(
            MayName.Select(f =>
                File.Exists(Path.Combine(TestPaths.RepoRoot, f)) &&
                Names.IsMatch(File.ReadAllText(Path.Combine(TestPaths.RepoRoot, f)))),
            Is.All.True, "the allowed list names a file that moved, or that no longer holds the setting: update it");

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

    private static string Relative(string file) => Path.GetRelativePath(TestPaths.RepoRoot, file).Replace('\\', '/');
}
