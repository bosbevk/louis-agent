using LouisAgent.Testing.Repository;

namespace LouisAgent.Core.Tests.Docs.Instructions;

/// <summary>
/// Keeps what Claude Code loads into its context short: every CLAUDE.md in the repo, every rules file in
/// .claude/rules/ and every skill has at most 200 lines, the size Claude Code's own guidance gives for a CLAUDE.md. A
/// skill may be longer by that guidance, but only its start is kept when a long session is compacted, so ours stay
/// short.
/// </summary>
/// <remarks>
/// A plain rule, not a ratchet: these files are few, so there is no list to shrink. What doesn't fit goes to an ADR
/// (the why), a path-scoped rules file (the how) or a guide in docs/guides/.
/// </remarks>
public class ClaudeMdSizeTests
{
    private const int Limit = 200;

    /// <summary>What a worktree's <c>.git</c> file holds: where its repository's history is kept.</summary>
    private const string GitFileText = "gitdir: elsewhere";

    private string _root = "";

    /// <summary>A new empty folder for a test to build its tree in.</summary>
    [SetUp]
    public void MakeTheRoot() => _root = Directory.CreateTempSubdirectory("claude-files-").FullName;

    /// <summary>Takes the tree away again.</summary>
    [TearDown]
    public void DeleteTheRoot() => Directory.Delete(_root, recursive: true);

    /// <summary>
    /// Every CLAUDE.md and every rules file is at most 200 lines, blank lines counted: each line costs context.
    /// </summary>
    [Test]
    public void EveryClaudeFile_HoldsAtMost200Lines()
    {
        var over = ListClaudeFiles(TestPaths.RepoRoot)
            .Select(file => (File: Path.GetRelativePath(TestPaths.RepoRoot, file).Replace('\\', '/'),
                Lines: File.ReadAllLines(file).Length))
            .Where(f => f.Lines > Limit)
            .OrderBy(f => f.File)
            .Select(f => $"{f.File} ({f.Lines} lines)")
            .ToList();

        Assert.That(over, Is.Empty,
            $"""
             A CLAUDE.md or a .claude/rules/ file holds at most {Limit} lines; every session loads it, so what
             doesn't fit goes to an ADR, a rules file or a guide:
               {string.Join("\n  ", over)}
             """);
    }

    /// <summary>
    /// A worktree is a whole other copy of the repository, so its CLAUDE.md is never counted as ours.
    /// </summary>
    [Test]
    public void AClaudeFileInsideAWorktree_IsNotListed()
    {
        string worktree = Directory.CreateDirectory(Path.Combine(_root, ".claude", "worktrees", "other")).FullName;
        File.WriteAllText(Path.Combine(worktree, ".git"), GitFileText);
        File.WriteAllLines(Path.Combine(worktree, "CLAUDE.md"), Enumerable.Repeat("a line", Limit + 1));
        File.WriteAllText(Path.Combine(_root, "CLAUDE.md"), "a line");

        var listed = ListClaudeFiles(_root).Select(file => Path.GetRelativePath(_root, file));

        Assert.That(listed, Is.EqualTo(new[] { "CLAUDE.md" }));
    }

    /// <summary>The files Claude Code loads as instructions: every CLAUDE.md, the rules files and the skills.</summary>
    private static IEnumerable<string> ListClaudeFiles(string root)
    {
        var claudeMds = RepositoryWalk.EnumerateFiles(root, "CLAUDE.md");
        string rules = Path.Combine(root, ".claude", "rules");
        var ruleFiles = Directory.Exists(rules) ? Directory.EnumerateFiles(rules, "*.md") : [];
        string skills = Path.Combine(root, ".claude/skills");
        var skillFiles = Directory.Exists(skills) ? RepositoryWalk.EnumerateFiles(skills, "SKILL.md") : [];
        return claudeMds.Concat(ruleFiles).Concat(skillFiles);
    }
}
