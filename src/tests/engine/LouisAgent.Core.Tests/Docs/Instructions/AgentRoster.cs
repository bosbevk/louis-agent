using System.Text.Json;

namespace LouisAgent.Core.Tests.Docs.Instructions;

/// <summary>
/// Reads the agent files, the guards' lists, <c>settings.json</c>, CI and the Owners table under a root, and says where
/// they disagree. A name kept in several places drifts apart, so each line it returns names the place out of step.
/// </summary>
internal static class AgentRoster
{
    internal const string ModelGuard = "model-guard.sh";
    internal const string EffortGuard = "reviewer-effort-guard.sh";
    internal const string ReadOnlyGuard = "read-only-guard.sh";
    internal const string GitGuard = "git-guard.sh";
    internal const string PathGuard = "path-guard.sh";
    private const string Rider = "mcp__rider__";
    private const string ReviewerModel = "claude-opus-5-5";

    /// <summary>
    /// How long a guard may take before Claude Code stops it, and its <c>onFailure: block</c> refuses the call.
    /// </summary>
    private const int GuardTimeoutSeconds = 10;

    /// <summary>The files every check reads.</summary>
    internal static readonly string[] Inputs =
    [
        ".claude/agents", ".codex/agents", ".claude/hooks", ".claude/settings.json", ".github/workflows/ci.yml"
    ];

    /// <summary>Each guard's script and the matcher its entry in <c>settings.json</c> carries.</summary>
    internal static readonly (string Script, string Matcher)[] Guards =
    [
        (ModelGuard, "Agent"),
        (EffortGuard, "*"),
        (ReadOnlyGuard, "Bash|PowerShell"),
        (GitGuard, "Bash|PowerShell"),
        (PathGuard, "Write|Edit|" + Rider + "reformat_file|" + Rider + "rename_refactoring|" + Rider +
                    "safe_delete|" + Rider + "move_type_to_namespace")
    ];

    private static readonly string[] Reviewers = ["code-reviewer", "boundary-reviewer", "plan-reviewer"];

    /// <summary>Agents the Owners table leaves out: the reviewers and the investigator.</summary>
    private static readonly string[] NotInOwnersTable = [.. Reviewers, "investigator"];

    private static readonly string[] Reading = ["Read", "Grep", "Glob", "Bash", "WebFetch", "WebSearch"];

    private static readonly string[] RiderReading =
    [
        Rider + "get_file_problems", Rider + "lint_files", Rider + "search_symbol", Rider + "get_symbol_info",
        Rider + "search_text", Rider + "search_regex", Rider + "findTests", Rider + "get_project_problems"
    ];

    private static readonly string[] Writing = [.. Reading, "Write", "Edit"];

    private static readonly string[] Building =
    [
        .. Writing, "PowerShell", "Monitor", .. RiderReading, Rider + "reformat_file", Rider + "rename_refactoring",
        Rider + "safe_delete", Rider + "move_type_to_namespace", Rider + "build_solution_start",
        Rider + "build_solution_state"
    ];

    /// <summary>What each agent may use and preloads, as the plan and its approved changes say.</summary>
    private static readonly Dictionary<string, (string[] Tools, string[] Skills)> Expected = new()
    {
        ["code-reviewer"] = ([.. Reading, .. RiderReading], ["review-the-code"]),
        ["boundary-reviewer"] = ([.. Reading, .. RiderReading], ["review-a-boundary"]),
        ["plan-reviewer"] = ([.. Reading, .. RiderReading], ["review-a-plan"]),
        ["investigator"] = ([.. Reading, .. RiderReading], ["investigate-a-finding"]),
        ["software-engineer"] = (Building, ["do-a-step", "fix-a-bug", "investigate-a-finding"]),
        ["technical-writer"] = (Writing,
            ["write-the-docs", "write-a-skill", "draw-a-diagram", "investigate-a-finding", "plan-a-feature"]),
        ["frontend-engineer"] = (
            [.. Writing, Rider + "get_file_problems", Rider + "lint_files", Rider + "reformat_file"],
            ["check-a-page", "do-a-step"]),
        ["ai-engineer"] = (Writing,
            ["write-a-prompt", "describe-a-tool", "do-a-step", "plan-a-feature", "investigate-a-finding"]),
        ["product-manager"] = ([.. Writing, .. RiderReading], ["plan-a-feature", "investigate-a-finding"]),
        ["systems-architect"] = (Reading, ["design-a-system", "plan-a-feature"]),
        ["software-architect"] = (Reading, ["design-a-system", "plan-a-feature"]),
        ["test-engineer"] = (Reading, ["plan-verification", "plan-a-feature"]),
        ["web-designer"] = (Reading, ["design-a-page"]),
    };

    /// <summary>
    /// Every disagreement the checks find under a root, each saying where. A test hands it a copy of the repository
    /// with one defect planted.
    /// </summary>
    internal static List<string> FindProblems(string root)
    {
        var problems = new List<string>();
        var agents = ReadAgents(root, problems);
        CheckAgents(agents, problems);
        CheckPointers(root, agents, problems);
        CheckGuardLists(root, agents, problems);
        CheckSettings(root, problems);
        CheckCi(root, problems);
        CheckSkills(root, problems);
        return problems;
    }

    /// <summary>No skill holds a shell command Claude Code runs as the skill loads, which no guard sees.</summary>
    private static void CheckSkills(string root, List<string> problems)
    {
        string skills = Path.Combine(root, ".claude/skills");
        var files = Directory.Exists(skills) ? Directory.EnumerateFiles(skills, "*", SearchOption.AllDirectories) : [];
        foreach (string file in files.Where(file => File.ReadLines(file).Any(InjectsACommand)))
            problems.Add($"{Path.GetRelativePath(root, file).Replace('\\', '/')} injects a shell command");
    }

    /// <summary>
    /// A line Claude Code runs as a command: a <c>!</c> and a backtick at its start or after a space, or a fence
    /// opened with three backticks and a <c>!</c>.
    /// </summary>
    private static bool InjectsACommand(string line) =>
        line.TrimStart().StartsWith("```!", StringComparison.Ordinal) ||
        Enumerable.Range(0, line.Length).Any(at =>
            line.AsSpan(at).StartsWith("!`") && (at == 0 || char.IsWhiteSpace(line[at - 1])));

    /// <summary>Reads each agent file's top block: its name, and its fields as lists.</summary>
    private static List<Agent> ReadAgents(string root, List<string> problems)
    {
        string folder = Path.Combine(root, ".claude/agents");
        var files = Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.md").Order().ToList() : [];
        if (files.Count == 0) problems.Add("found no agents under .claude/agents");

        return files.Select(file => new Agent(Path.GetFileNameWithoutExtension(file), ReadFields(file))).ToList();
    }

    /// <summary>The lines between a file's two <c>---</c> marks: each key's value, or the list under it.</summary>
    private static Dictionary<string, List<string>> ReadFields(string file)
    {
        var fields = new Dictionary<string, List<string>>();
        string key = "";
        foreach (string line in File.ReadAllLines(file).Skip(1).TakeWhile(line => line.Trim() != "---"))
        {
            if (line.TrimStart().StartsWith("- ") && key != "")
            {
                fields[key].Add(line.Trim()[2..].Trim());
                continue;
            }

            int colon = line.IndexOf(':');
            if (colon < 0 || char.IsWhiteSpace(line[0])) continue;
            key = line[..colon];
            string value = line[(colon + 1)..].Trim();
            fields[key] = value.Length == 0 ? [] : [.. value.Split(',', StringSplitOptions.TrimEntries)];
        }

        return fields;
    }

    /// <summary>
    /// Each agent has its expected tools and skills, never <c>Agent</c> or <c>NotebookEdit</c>, and a reviewer its pin.
    /// </summary>
    private static void CheckAgents(List<Agent> agents, List<string> problems)
    {
        foreach (var agent in agents)
        {
            if (!Expected.TryGetValue(agent.Name, out var expected))
            {
                problems.Add($"{agent.Name} has no expected tools and skills in AgentRoster");
                continue;
            }

            AddDifference(problems, $"{agent.Name}'s tools", agent.ReadAll("tools"), expected.Tools);
            AddDifference(problems, $"{agent.Name}'s skills", agent.Skills, expected.Skills);
            foreach (string tool in new[] { "Agent", "NotebookEdit" }.Intersect(agent.ReadAll("tools")))
                problems.Add($"{agent.Name} is granted {tool}");
        }

        foreach (string name in Reviewers.Except(agents.Select(agent => agent.Name)))
            problems.Add($"the reviewer {name} has no agent file");

        foreach (var reviewer in agents.Where(agent => Reviewers.Contains(agent.Name)))
        {
            if (reviewer.ReadOne("model") != ReviewerModel)
                problems.Add($"{reviewer.Name}'s model isn't {ReviewerModel}");
            if (reviewer.ReadOne("effort") != "high") problems.Add($"{reviewer.Name}'s effort isn't high");
            if (reviewer.ReadOne("isolation") != "worktree")
                problems.Add($"{reviewer.Name}'s isolation isn't worktree");
            foreach (string tool in new[] { "Write", "Edit" }.Except(reviewer.ReadAll("disallowedTools")))
                problems.Add($"{reviewer.Name}'s disallowedTools lacks {tool}");
        }
    }

    /// <summary>Each agent has a Codex pointer that names it and its Claude file.</summary>
    private static void CheckPointers(string root, List<Agent> agents, List<string> problems)
    {
        foreach (var agent in agents)
        {
            string pointer = Path.Combine(root, $".codex/agents/{agent.Name}.toml");
            string text = File.Exists(pointer) ? File.ReadAllText(pointer) : "";
            if (!text.Contains($"name = \"{agent.Name}\"") || !text.Contains($".claude/agents/{agent.Name}.md"))
                problems.Add($"{agent.Name} has no Codex pointer naming it and its Claude file");
        }
    }

    /// <summary>The guards' lists against the agents' files, and the git guard's against the other's.</summary>
    private static void CheckGuardLists(string root, List<Agent> agents, List<string> problems)
    {
        var all = agents.Select(agent => agent.Name).ToList();
        var writers = agents.Where(agent => agent.ReadAll("tools").Contains("Write")).ToList();
        var readOnly = agents.Except(writers).Select(agent => agent.Name).ToList();
        var unlocked = writers.Where(agent => agent.Name is "software-engineer").Select(agent => agent.Name);

        var judged = ReadList(root, ModelGuard, "judged_agents", problems);
        var pinned = ReadList(root, ModelGuard, "pinned_agents", problems);
        AddDifference(problems, "model-guard.sh's judged and pinned agents", [.. judged, .. pinned], all);
        AddDifference(problems, "model-guard.sh's pinned agents", pinned, Reviewers);

        var readOnlyJudged = ReadList(root, ReadOnlyGuard, "judged", problems);
        AddDifference(problems, "read-only-guard.sh's judged agents", readOnlyJudged, readOnly);

        var unlockedByGit = ReadList(root, GitGuard, "unlocked", problems);
        AddDifference(problems, "git-guard.sh's unlocked agents", unlockedByGit, unlocked);

        var fetchers = ReadList(root, ReadOnlyGuard, "fetchers", problems);
        var checkers = ReadList(root, ReadOnlyGuard, "checkers", problems);
        var gitFetchers = ReadList(root, GitGuard, "fetchers", problems);
        var gitCheckers = ReadList(root, GitGuard, "checkers", problems);
        AddDifference(problems, "the fetchers of git-guard.sh and read-only-guard.sh", gitFetchers, fetchers);
        AddDifference(problems, "the checkers of git-guard.sh and read-only-guard.sh", gitCheckers, checkers);
        AddDifference(problems, "the fetchers", fetchers, [.. Reviewers, "investigator"]);
        AddDifference(problems, "the checkers", checkers, Reviewers);

        var effort = ReadList(root, EffortGuard, "reviewers", problems);
        AddDifference(problems, "reviewer-effort-guard.sh's reviewers", effort, Reviewers);

        var rowAgents = ReadPathRowAgents(root, problems);
        foreach (var writer in writers.Where(agent => !rowAgents.Contains(agent.Name)))
            problems.Add($"{writer.Name} has no row in path-guard.sh");

        string[] listed = [.. judged, .. pinned, .. readOnlyJudged, .. unlockedByGit, .. effort, .. rowAgents];
        CheckOwnersTable(root, listed, problems);
    }

    /// <summary>The names in a guard's <c>name="a b"</c> or <c>name="a|b"</c> line; no line is a problem.</summary>
    private static List<string> ReadList(string root, string script, string variable, List<string> problems)
    {
        string path = Path.Combine(root, ".claude/hooks", script);
        string prefix = variable + "=\"";
        var lines = File.Exists(path) ? File.ReadAllLines(path) : [];
        string? line = lines.FirstOrDefault(text => text.StartsWith(prefix));
        if (line is null)
        {
            problems.Add($"{script} found no list {variable}");
            return [];
        }

        string words = line[prefix.Length..].TrimEnd().TrimEnd('"');
        return [.. words.Split([' ', '|'], StringSplitOptions.RemoveEmptyEntries)];
    }

    /// <summary>The agents the path guard's table names, from the first quoted word of each <c>row</c> line.</summary>
    private static HashSet<string> ReadPathRowAgents(string root, List<string> problems)
    {
        string path = Path.Combine(root, ".claude/hooks", PathGuard);
        var rows = File.Exists(path) ? File.ReadAllLines(path).Where(line => line.StartsWith("row \"")).ToList() : [];
        if (rows.Count == 0) problems.Add("path-guard.sh found no rows");

        return rows.SelectMany(row => row.Split('"')[1].Split(' ')).ToHashSet();
    }

    /// <summary>The routing skill's file, in the one folder that starts <c>route-</c>; empty when none.</summary>
    internal static string FindOwnersFile(string root)
    {
        string skills = Path.Combine(root, ".claude/skills");
        var folders = Directory.Exists(skills) ? Directory.EnumerateDirectories(skills, "route-*") : [];
        return folders.Select(folder => Path.Combine(folder, "SKILL.md")).FirstOrDefault() ?? "";
    }

    /// <summary>Every agent a guard lists is a row of the Owners table, but the named exceptions.</summary>
    private static void CheckOwnersTable(string root, IEnumerable<string> listed, List<string> problems)
    {
        string path = FindOwnersFile(root);
        var lines = File.Exists(path) ? File.ReadAllLines(path) : [];
        var table = lines.SkipWhile(line => line != "## Owners").Skip(1).TakeWhile(line => !line.StartsWith("## "))
            .Where(line => line.StartsWith('|')).ToList();
        if (table.Count == 0) problems.Add("the routing skill found no Owners table");

        foreach (string name in listed.Except(NotInOwnersTable).Distinct())
            if (!table.Any(row => row.Contains($"| {name}")))
                problems.Add($"{name} is in a guard's list but not in the Owners table");
    }

    /// <summary>Each of the five guards has its entry in <c>settings.json</c>, and the fork is denied.</summary>
    private static void CheckSettings(string root, List<string> problems)
    {
        string path = Path.Combine(root, ".claude/settings.json");
        if (!File.Exists(path))
        {
            problems.Add("settings.json found no file");
            return;
        }

        using var settings = JsonDocument.Parse(File.ReadAllText(path));
        var top = settings.RootElement;
        if (top.TryGetProperty("agent", out _)) problems.Add("settings.json has an agent key");

        var deny = top.TryGetProperty("permissions", out var permissions) &&
                   permissions.TryGetProperty("deny", out var list)
            ? list.EnumerateArray().Select(rule => rule.GetString()).ToList()
            : [];
        if (!deny.Contains("Agent(fork)")) problems.Add("settings.json's permissions.deny lacks Agent(fork)");

        var entries = top.TryGetProperty("hooks", out var hooks) && hooks.TryGetProperty("PreToolUse", out var before)
            ? before.EnumerateArray().SelectMany(entry => entry.GetProperty("hooks").EnumerateArray()
                .Select(hook => (Matcher: ReadString(entry, "matcher"), Hook: hook))).ToList()
            : [];

        foreach (var (_, hook) in entries)
        {
            string command = ReadString(hook, "command");
            string script = command.Split('/').Last();
            if (command.Contains("/.claude/hooks/") && !File.Exists(Path.Combine(root, ".claude/hooks", script)))
                problems.Add($"settings.json names a missing script {script}");
        }

        foreach (var (script, matcher) in Guards) CheckEntry(entries, script, matcher, problems);
    }

    /// <summary>One guard's entry: found, matcher, <c>onFailure: block</c>, and its timeout.</summary>
    private static void CheckEntry(
        List<(string Matcher, JsonElement Hook)> entries, string script, string matcher, List<string> problems)
    {
        var found = entries.Where(entry => ReadString(entry.Hook, "command").EndsWith("/" + script)).ToList();
        if (found.Count == 0)
        {
            problems.Add($"settings.json has no entry for {script}");
            return;
        }

        var (actual, hook) = found[0];
        if (actual != matcher) problems.Add($"settings.json's matcher for {script} isn't {matcher}");
        if (ReadString(hook, "onFailure") != "block")
            problems.Add($"settings.json's entry for {script} lacks onFailure block");
        bool timed = hook.TryGetProperty("timeout", out var timeout) && timeout.GetInt32() == GuardTimeoutSeconds;
        if (!timed) problems.Add($"settings.json's entry for {script} lacks a timeout of {GuardTimeoutSeconds}");
    }

    /// <summary>A string property of a JSON element, or empty when it has none.</summary>
    private static string ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.GetString() ?? "" : "";

    /// <summary>Both CI jobs parse the guards' scripts and run their suites, in lines that aren't comments.</summary>
    private static void CheckCi(string root, List<string> problems)
    {
        string path = Path.Combine(root, ".github/workflows/ci.yml");
        var lines = File.Exists(path) ? File.ReadAllLines(path) : [];
        foreach (string job in new[] { "build-and-test", "guards-on-windows" })
        {
            var block = lines.SkipWhile(line => line != $"  {job}:").Skip(1)
                .TakeWhile(line => !IsJobLine(line))
                .Where(line => !line.TrimStart().StartsWith('#')).ToList();
            if (!block.Any(line => line.Contains("bash -n "))) problems.Add($"CI job {job} has no bash -n step");
            if (!block.Any(line => line.Contains("test-*.sh"))) problems.Add($"CI job {job} runs no guard suite");
        }
    }

    /// <summary>A line that starts a job: two spaces, a name, a colon.</summary>
    private static bool IsJobLine(string line) =>
        line.Length > 2 && line.StartsWith("  ") && line[2] is not (' ' or '#') && line.EndsWith(':');

    /// <summary>The two lists are the same set of names, or a problem says which names differ.</summary>
    private static void AddDifference(
        List<string> problems, string what, IEnumerable<string> actual, IEnumerable<string> expected)
    {
        var have = actual.ToList();
        var want = expected.ToList();
        var missing = want.Except(have).ToList();
        var extra = have.Except(want).ToList();
        if (missing.Count + extra.Count == 0) return;

        problems.Add($"{what}: missing [{string.Join(", ", missing)}], extra [{string.Join(", ", extra)}]");
    }

    /// <summary>An agent file: its name, and each field of its top block as a list.</summary>
    private sealed record Agent(string Name, Dictionary<string, List<string>> Fields)
    {
        /// <summary>The skills it preloads.</summary>
        public List<string> Skills => ReadAll(nameof(Skills).ToLowerInvariant());

        /// <summary>The field's items, none when the file lacks it.</summary>
        public List<string> ReadAll(string key) => Fields.GetValueOrDefault(key, []);

        /// <summary>The field's one value, or empty when it has none or several.</summary>
        public string ReadOne(string key) => ReadAll(key) is [var only] ? only : "";
    }
}
