using System.Text.Json.Nodes;
using static LouisAgent.Core.Tests.Docs.Instructions.AgentRoster;

namespace LouisAgent.Core.Tests.Docs.Instructions;

/// <summary>
/// Keeps the agent files, the guards' lists, <c>settings.json</c>, CI and the Owners table saying the same thing: the
/// real repository passes, and a copy with one defect planted names that defect.
/// </summary>
public class AgentRosterTests
{
    private string _root = "";

    /// <summary>Copies the checks' inputs into a new temporary root for a test to plant a defect in.</summary>
    [SetUp]
    public void CopyTheInputs()
    {
        _root = Directory.CreateTempSubdirectory("agent-roster-").FullName;
        string owners = Path.GetRelativePath(TestPaths.RepoRoot, FindOwnersFile(TestPaths.RepoRoot));
        foreach (string input in Inputs.Append(owners))
        {
            string from = Path.Combine(TestPaths.RepoRoot, input);
            string to = Path.Combine(_root, input);
            if (File.Exists(from))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.Copy(from, to);
                continue;
            }

            Directory.CreateDirectory(to);
            foreach (string file in Directory.EnumerateFiles(from))
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }
    }

    /// <summary>Takes the temporary root away again.</summary>
    [TearDown]
    public void DeleteTheRoot() => Directory.Delete(_root, recursive: true);

    /// <summary>The real repository's agents, guards, settings, CI and Owners table agree.</summary>
    [Test]
    public void TheRepository_KeepsItsRosterInStep() =>
        Assert.That(FindProblems(TestPaths.RepoRoot), Is.Empty);

    /// <summary>A root with nothing in it is a problem, not a pass, since reading nothing proves nothing.</summary>
    [Test]
    public void ARootWithNoAgents_IsFound()
    {
        string empty = Directory.CreateDirectory(Path.Combine(_root, "empty")).FullName;

        Assert.That(FindProblems(empty), Has.Some.Contain("found no agents"));
    }

    /// <summary>A guard whose list the check can't find is a problem, not an empty list.</summary>
    [Test]
    public void AListTheCheckCannotFind_IsFound()
    {
        Plant(".claude/hooks/model-guard.sh", "judged_agents=", "judged_agentz=");

        Assert.That(FindProblems(_root), Has.Some.Contain("found no list judged_agents"));
    }

    /// <summary>An agent missing from a guard's list is named, with the guard.</summary>
    [TestCase(ModelGuard, "judged_agents=\"investigator ", "judged_agents=\"", "investigator")]
    [TestCase(ReadOnlyGuard, "judged=\"investigator ", "judged=\"", "investigator")]
    [TestCase(GitGuard, "unlocked=\"software-engineer\"", "unlocked=\"\"", "software-engineer")]
    public void AnAgentMissingFromAGuardsList_IsFound(string guard, string from, string to, string agent)
    {
        Plant($".claude/hooks/{guard}", from, to);

        Assert.That(FindProblems(_root), Has.Some.Contain(guard).And.Contain(agent));
    }

    /// <summary>An agent a guard lists but the Owners table lacks is found, the named exceptions aside.</summary>
    [Test]
    public void AnAgentMissingFromTheOwnersTable_IsFound()
    {
        Plant(Path.GetRelativePath(_root, FindOwnersFile(_root)), "| test-engineer |", "| nobody |");

        Assert.That(FindProblems(_root), Has.Some.Contain("Owners table").And.Contain("test-engineer"));
    }

    /// <summary>
    /// Only the reviewers and the investigator may be left out of the Owners table, so a guard that lists the
    /// implementer, which is gone, is found.
    /// </summary>
    [Test]
    public void TheImplementerInAGuardsList_IsFound()
    {
        Plant(".claude/hooks/git-guard.sh", "unlocked=\"software-engineer\"",
            "unlocked=\"implementer software-engineer\"");

        Assert.That(FindProblems(_root), Has.Some.Contain("Owners table").And.Contain("implementer"));
    }

    /// <summary>The settings lock holds every agent but the software engineer, a read-only one too.</summary>
    [Test]
    public void AReaderLeftOutOfTheSettingsLock_IsFound()
    {
        Plant(".claude/hooks/git-guard.sh", "unlocked=\"software-engineer\"",
            "unlocked=\"software-engineer code-reviewer\"");

        Assert.That(FindProblems(_root), Has.Some.Contain("unlocked").And.Contain("extra [code-reviewer]"));
    }

    /// <summary>A builder the path guard has no row for could write nowhere, so it is found.</summary>
    [Test]
    public void ABuilderWithNoPathRow_IsFound()
    {
        Plant(".claude/hooks/path-guard.sh", "row \"product-manager\"", "row \"nobody\"");
        Plant(".claude/hooks/path-guard.sh", "ai-engineer product-manager\"", "ai-engineer\"");

        Assert.That(FindProblems(_root), Has.Some.Contain("path-guard.sh").And.Contain("product-manager"));
    }

    /// <summary>A guard's entry with the wrong matcher would judge the wrong tools.</summary>
    [TestCaseSource(nameof(GuardScripts))]
    public void AGuardWithTheWrongMatcher_IsFound(string script)
    {
        EditSettings(settings => EntryOf(settings, script)["matcher"] = "Nothing");

        Assert.That(FindProblems(_root), Has.Some.Contain(script).And.Contain("matcher"));
    }

    /// <summary>A guard that doesn't block lets the call through when it breaks.</summary>
    [TestCaseSource(nameof(GuardScripts))]
    public void AGuardWithoutOnFailureBlock_IsFound(string script)
    {
        EditSettings(settings => HookOf(settings, script).Remove("onFailure"));

        Assert.That(FindProblems(_root), Has.Some.Contain(script).And.Contain("onFailure"));
    }

    /// <summary>An entry naming a script that isn't there guards nothing.</summary>
    [Test]
    public void AnEntryNamingAMissingScript_IsFound()
    {
        Plant(".claude/settings.json", "reviewer-effort-guard.sh", "reviewer-effort-gard.sh");

        Assert.That(FindProblems(_root), Has.Some.Contain("missing script").And.Contain("reviewer-effort-gard.sh"));
    }

    /// <summary>Each guard reads a call a character at a time, so it needs its 10-second timeout to fail shut.</summary>
    [TestCaseSource(nameof(GuardScripts))]
    public void AGuardWithoutItsTimeout_IsFound(string script)
    {
        EditSettings(settings => HookOf(settings, script).Remove("timeout"));

        Assert.That(FindProblems(_root), Has.Some.Contain(script).And.Contain("timeout"));
    }

    /// <summary>
    /// A skill's injected shell command runs as the skill loads, where no guard sees it, so a skill holding one is
    /// found, in either form Claude Code runs; a <c>!</c> after another letter is text.
    /// </summary>
    [TestCase("Run !`git status` first.", true)]
    [TestCase("!`git push`", true)]
    [TestCase("\t!`rm -rf src`", true)]
    [TestCase("```!", true)]
    [TestCase("  ```!", true)]
    [TestCase("KEY=!`cmd` stays text.", false)]
    [TestCase("```bash", false)]
    public void ASkillThatInjectsAShellCommand_IsFound(string line, bool found)
    {
        string skill = Path.Combine(_root, ".claude/skills/planted/SKILL.md");
        Directory.CreateDirectory(Path.GetDirectoryName(skill)!);
        File.WriteAllLines(skill, ["# Planted", line, "```", "done"]);

        var injecting = FindProblems(_root)
            .Where(problem => problem.Contains("planted/SKILL.md injects a shell command"));

        Assert.That(injecting, found ? Is.Not.Empty : Is.Empty);
    }

    /// <summary>Forks are denied by <c>Agent(fork)</c>; without it a fork runs outside every guard's list.</summary>
    [Test]
    public void AMissingForkDenyRule_IsFound()
    {
        EditSettings(settings => settings["permissions"]!["deny"] = new JsonArray());

        Assert.That(FindProblems(_root), Has.Some.Contain("Agent(fork)"));
    }

    /// <summary>An <c>agent</c> key would give the main session an <c>agent_type</c> for the guards to judge.</summary>
    [Test]
    public void AnAgentKeyInSettings_IsFound()
    {
        EditSettings(settings => settings["agent"] = "software-engineer");

        Assert.That(FindProblems(_root), Has.Some.Contain("agent key"));
    }

    /// <summary>Both CI jobs run the guards' suites and parse their scripts, each from its own lines.</summary>
    [TestCase("build-and-test", "bash -n \"$script\"", "bash -x \"$script\"")]
    [TestCase("build-and-test", "for suite in .claude/hooks/test-*.sh", "for suite in .claude/hooks/test-none.sh")]
    [TestCase("guards-on-windows", "bash -n \"$script\"", "bash -x \"$script\"")]
    [TestCase("guards-on-windows", "for suite in .claude/hooks/test-*.sh", "for suite in .claude/hooks/test-none.sh")]
    public void ACiJobWithoutTheGuardsSteps_IsFound(string job, string from, string to)
    {
        Plant(".github/workflows/ci.yml", from, to, after: $"  {job}:");

        Assert.That(FindProblems(_root), Has.Some.Contain(job));
    }

    /// <summary>The git guard's and the read-only guard's fetch and checkout lists must agree.</summary>
    [TestCase("fetchers=\"investigator ", "fetchers=\"", "fetchers")]
    [TestCase("checkers=\"code-reviewer ", "checkers=\"", "checkers")]
    public void TwoGuardsDisagreeingOnWhoMayFetchOrCheckOut_IsFound(string from, string to, string list)
    {
        Plant(".claude/hooks/git-guard.sh", from, to);

        Assert.That(FindProblems(_root), Has.Some.Contain(list));
    }

    /// <summary>A reviewer is pinned to Opus at high, held from writing, and runs in a worktree of its own.</summary>
    [TestCase("model: claude-opus-5-5", "model: claude-sonnet-5-5", "model")]
    [TestCase("effort: high", "effort: medium", "effort")]
    [TestCase("disallowedTools:", "disallowedToolz:", "disallowedTools")]
    [TestCase("isolation: worktree", "isolation: none", "isolation")]
    public void AReviewerThatIsNotPinned_IsFound(string from, string to, string field)
    {
        Plant(".claude/agents/code-reviewer.md", from, to);

        Assert.That(FindProblems(_root), Has.Some.Contain("code-reviewer").And.Contain(field));
    }

    /// <summary>An agent's tools are its expected list, and never <c>Agent</c> or <c>NotebookEdit</c>.</summary>
    [TestCase("  - Monitor", "  - PowerShell", "software-engineer", "tools")]
    [TestCase("  - WebSearch", "  - Agent", "software-architect", "granted Agent")]
    [TestCase("  - WebSearch", "  - NotebookEdit", "test-engineer", "granted NotebookEdit")]
    public void AnAgentWithUnexpectedTools_IsFound(string from, string to, string agent, string said)
    {
        Plant($".claude/agents/{agent}.md", from, to);

        Assert.That(FindProblems(_root), Has.Some.Contain(agent).And.Contain(said));
    }

    /// <summary>The AI engineer drafts a plan's prompts, so it preloads plan-a-feature.</summary>
    [Test]
    public void TheAiEngineerWithoutPlanAFeature_IsFound()
    {
        Plant(".claude/agents/ai-engineer.md", "  - plan-a-feature", "  - investigate-a-finding");

        Assert.That(FindProblems(_root), Has.Some.Contain("ai-engineer").And.Contain("plan-a-feature"));
    }

    /// <summary>Codex reads a pointer file for each agent, so an agent without one is found.</summary>
    [Test]
    public void AnAgentWithNoCodexPointer_IsFound()
    {
        File.Delete(Path.Combine(_root, ".codex/agents/web-designer.toml"));

        Assert.That(FindProblems(_root), Has.Some.Contain("web-designer").And.Contain("Codex"));
    }

    /// <summary>The guards' script names, one test per guard.</summary>
    private static IEnumerable<string> GuardScripts() => Guards.Select(guard => guard.Script);

    /// <summary>Changes the first <c>from</c> after a marker in a copied file, and fails if it isn't there.</summary>
    private void Plant(string file, string from, string to, string after = "")
    {
        string path = Path.Combine(_root, file);
        string text = File.ReadAllText(path);
        int start = text.IndexOf(after, StringComparison.Ordinal);
        int at = text.IndexOf(from, start, StringComparison.Ordinal);
        Assert.That(at, Is.GreaterThanOrEqualTo(0), $"{file} holds {from}");
        File.WriteAllText(path, text[..at] + to + text[(at + from.Length)..]);
    }

    /// <summary>Rewrites the copied <c>settings.json</c> through an edit of its JSON.</summary>
    private void EditSettings(Action<JsonNode> edit)
    {
        string path = Path.Combine(_root, ".claude/settings.json");
        var settings = JsonNode.Parse(File.ReadAllText(path))!;
        edit(settings);
        File.WriteAllText(path, settings.ToJsonString());
    }

    /// <summary>The <c>PreToolUse</c> entry that runs a guard's script.</summary>
    private static JsonObject EntryOf(JsonNode settings, string script) =>
        settings["hooks"]!["PreToolUse"]!.AsArray()
            .Single(entry =>
                entry!["hooks"]!.AsArray().Any(hook => hook!["command"]!.GetValue<string>().EndsWith(script)))!
            .AsObject();

    /// <summary>The hook inside a guard's entry.</summary>
    private static JsonObject HookOf(JsonNode settings, string script) =>
        EntryOf(settings, script)["hooks"]!.AsArray()[0]!.AsObject();
}
