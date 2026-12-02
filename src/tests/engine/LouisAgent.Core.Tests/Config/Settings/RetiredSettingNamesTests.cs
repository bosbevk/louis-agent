using LouisAgent.Abstractions.Prompts;
using LouisAgent.Choices;

namespace LouisAgent.Core.Tests.Config.Settings;

/// <summary>
/// No code, text or prompt names a setting nothing reads any more: every one is a key of its section now, such as
/// <c>Api:ApiKey</c>, so an old environment name sends a person or the model to a setting that does nothing.
/// </summary>
public class RetiredSettingNamesTests
{
    /// <summary>The folders whose code and prompts are held: the framework, the packs and the demos.</summary>
    private static readonly string[] Roots = ["src", "packs", "demos"];

    /// <summary>A test or a doc may name an old name on purpose, so neither is held here.</summary>
    private static readonly string[] Outside =
        ["/tests/", "Tests/", "/obj/", "/bin/", "/docs/", "/plans/", "/learning/"];

    /// <summary>The environment names the settings had before each became a key of its section.</summary>
    private static readonly string[] Retired =
    [
        "AGENT_API_KEY", "ADMIN_API_KEY", "AGENT_AUTH", "AGENT_PEERS", "AGENT_PEER_KEYS",
        "LLM_PROFILE", "LLM_PROVIDER", "LLM_MODEL", "LLM_ENDPOINT", "LLM_API_KEY", "LLM_MAX_RETRIES",
        "LLM_SESSION_PROFILES", "LLM_THINKING", "LLM_CACHE", "LOOKUP_LLMS",
        "BROWSER_URL", "BROWSER_USER_AGENT", "PAGE_RENDERER", "SEARXNG_URL", "WEB_SEARCH_PROVIDER", "WEB_REPLAY",
        "TAVILY_API_KEY", "GOOGLE_SEARCH_API_KEY", "GOOGLE_SEARCH_ENGINE_ID",
        "LOG_CONTENT", "LOG_DIRECTORY", "REPLAY_DIRECTORY", "USAGE_LEDGER", "USAGE_IN_CHAT",
        "PRICES_FILE", "PRICES_URL", "RATES_URL", "RATES_FILE", "RATES_FORMAT", "HOST_CULTURE", "DISPLAY_CURRENCY",
        "DEFAULT_VOICE", "ROLES_ENABLED", "HOST_TIME_ZONE", "TOOL_SEARCH", "WORKSPACE_ROOT", "SKILLS_DIRECTORY",
        "OPEN_IDENTITIES", "OPEN_SESSIONS_PER_DAY", "SESSION_STORE", "SESSION_RETENTION", "MONGO_URL",
        "MCP_API_KEY", "MCP_AUTH", "SITE_ADDRESS", "VISITOR_SALT", "STREAM_PACE", "RESEND_API_KEY",
        "NOW_GITHUB_TOKEN", "RIDER_MCP_ENDPOINT", "RIDER_MCP_AUTO_DISCOVER", "RIDER_MCP_PROJECT_PATH",
        "ACP_MOUNT_MAPPINGS", "PYTHON_PATH", "PYTHON_VENV", "POWERSHELL_PATH", "BASH_PATH", "SKILL_SHELL",
        "ORCHESTRATOR_SERVICE", "ORCHESTRATOR_SERVICE_ROOT", "ORCHESTRATOR_SERVICE_PROJECT",
        "ORCHESTRATOR_POLL_SECONDS", "ORCHESTRATOR_STATE_DIRECTORY", "ORCHESTRATOR_COMMS_LOG", "LOUIS_AGENT_URL",
        "LOUIS_AGENT_API_KEY",
    ];

    /// <summary>Every C# file and prompt under the held folders names no retired setting.</summary>
    [Test]
    public void NoCodeOrPrompt_NamesARetiredSetting()
    {
        var naming =
            from root in Roots
            from file in Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, root), "*.*",
                SearchOption.AllDirectories)
            where file.EndsWith(".cs", StringComparison.Ordinal) || IsPrompt(file)
            let path = Path.GetRelativePath(TestPaths.RepoRoot, file).Replace('\\', '/')
            where !Outside.Any(path.Contains)
            from line in File.ReadLines(file).Select((text, index) => (text, number: index + 1))
            from name in Retired
            where NamesWhole(line.text, name)
            select $"{path}:{line.number}: {name}";

        Assert.That(string.Join('\n', naming), Is.Empty);
    }

    /// <summary>A prompt the model reads: a skill, a voice or a principle, in markdown beside its code.</summary>
    private static bool IsPrompt(string file) =>
        file.EndsWith(".md", StringComparison.Ordinal) &&
        (file.Contains(PromptFolder.Skills.Wire(), StringComparison.Ordinal) ||
         file.Contains(PromptFolder.Agents.Wire(), StringComparison.Ordinal));

    /// <summary>
    /// Whether the line names the setting whole: <c>AGENT_API_KEY</c> counts, <c>LOUIS_AGENT_API_KEY</c> doesn't.
    /// </summary>
    private static bool NamesWhole(string line, string name)
    {
        for (int at = line.IndexOf(name, StringComparison.Ordinal);
             at >= 0;
             at = line.IndexOf(name, at + 1, StringComparison.Ordinal))
        {
            int after = at + name.Length;
            if (!IsNamePart(line, at - 1) && !IsNamePart(line, after)) return true;
        }

        return false;
    }

    /// <summary>Whether the character there carries a longer environment name on.</summary>
    private static bool IsNamePart(string line, int index) =>
        index >= 0 && index < line.Length && (char.IsAsciiLetterUpper(line[index]) || line[index] == '_');
}
