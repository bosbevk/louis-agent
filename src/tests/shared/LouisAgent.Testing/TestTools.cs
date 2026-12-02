using System.ComponentModel;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Choices;
using LouisAgent.Core.Agent.Catalog;

namespace LouisAgent.Testing;

/// <summary>
/// The toolsets an engine test needs by name now that core has no tools of its own. The names are the real ones, so a
/// test reads the way a session does, but nothing here is a real pack.
/// </summary>
public enum TestToolset
{
    DotNet,
    Git,
    Files,
    Python,
    PowerShell,
    Bash,
    Web,
    Calculator,
}

/// <summary>
/// A pack of small fake tools under the real toolset names, so the engine's tests prove the engine without a real pack.
/// Each declares the effect its real tool declares, so a host's approval policy treats it as it treats the real one.
/// </summary>
/// <remarks>
/// Test double, because the engine moves to its own package and its tests go with it: a real pack here would tie the
/// loop to what it loads. Register <see cref="Pack"/>'s prompts before the first prompt is read, as a host does.
/// </remarks>
public static class TestTools
{
    /// <summary>The fake pack.</summary>
    public static FakePack Pack { get; } = new("test-tools",
        [
            FakePack.Toolset(TestToolset.Files.Wire(), typeof(FakeFileTools),
                context => [new FakeFileTools(context.WorkspaceRoot)]),
            FakePack.Toolset(TestToolset.Git.Wire(), typeof(FakeGitTools), _ => [new FakeGitTools()]),
            FakePack.Toolset(TestToolset.DotNet.Wire(), typeof(FakeDotNetTools), _ => [new FakeDotNetTools()]),
            FakePack.Toolset(TestToolset.Python.Wire(), typeof(FakePythonTools), _ => [new FakePythonTools()]),
            FakePack.Toolset(TestToolset.PowerShell.Wire(), typeof(FakePowerShellTools),
                _ => [new FakePowerShellTools()]),
            FakePack.Toolset(TestToolset.Bash.Wire(), typeof(FakeBashTools), _ => [new FakeBashTools()]),
        ],
        new Dictionary<string, string>
        {
            [PackToolset.SkillFile(TestToolset.DotNet.Wire())] = "# .NET Skills\n\nBuilds things.",
            [PackToolset.SkillFile(TestToolset.Git.Wire())] =
                "---\nname: git\ndescription: The fake git toolset.\nmetadata:\n  loaded: GetStatus\n---\n" +
                "# Git Skills\n\nKeeps history.",
            [PackToolset.SkillFile(TestToolset.Files.Wire())] = "# Files Skills\n\nReads and writes.",
            [PackToolset.SkillFile(TestToolset.Python.Wire())] = "# Python Skills\n\nRuns Python.",
            [PackToolset.SkillFile(TestToolset.PowerShell.Wire())] = "# PowerShell Skills\n\nRuns PowerShell.",
            [PackToolset.SkillFile(TestToolset.Bash.Wire())] = "# Bash Skills\n\nRuns bash.",
        }, comesBeforeTheEngine: true);

    /// <summary>A fake pack named as the real web pack is, for a test whose identity names it.</summary>
    public static FakePack WebPack { get; } = new(TestToolset.Web.Wire(),
        [
            FakePack.Toolset(TestToolset.Web.Wire(), typeof(FakeWebTools), _ => [new FakeWebTools()]) with
            {
                ParallelSafe = true,
            },
        ],
        new Dictionary<string, string>
        {
            [PackToolset.SkillFile(TestToolset.Web.Wire())] = "# Web Skills\n\nSearches and reads.",
        }, comesBeforeTheEngine: true);

    /// <summary>
    /// A fake pack named as the real calculator pack is, with its one tool by the same name, for a test whose identity
    /// names it. The framework's tests under <c>src/</c> may reference no real pack (ADR 0076).
    /// </summary>
    public static FakePack CalculatorPack { get; } = new(TestToolset.Calculator.Wire(),
        [
            FakePack.Toolset(TestToolset.Calculator.Wire(), typeof(FakeCalculatorTools),
                _ => [new FakeCalculatorTools()]),
        ],
        new Dictionary<string, string>
        {
            [PackToolset.SkillFile(TestToolset.Calculator.Wire())] = "# Calculator Skills\n\nWorks sums out.",
        }, comesBeforeTheEngine: true);

    /// <summary>A catalogue holding them, and what core has.</summary>
    public static AgentCatalog Catalog { get; } = new([], [Pack, WebPack]);
}

/// <summary>The fake dotnet toolset.</summary>
public sealed class FakeDotNetTools
{
    /// <summary>Pretends to build.</summary>
    [Description("Builds a project.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string DotNetBuild() => "built";
}

/// <summary>The fake git toolset.</summary>
public sealed class FakeGitTools
{
    /// <summary>Pretends to read the status.</summary>
    [Description("Shows the repository's status.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string GetStatus() => "clean";
}

/// <summary>
/// The fake files toolset: it really reads and writes, as an engine test may read a file it just made.
/// </summary>
public sealed class FakeFileTools(string workspaceRoot)
{
    /// <summary>Reads the file.</summary>
    [Description("Reads a file.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string ReadWorkspaceFile([Description("Its path")] string relativePath) =>
        File.ReadAllText(Path.Combine(workspaceRoot, relativePath));

    /// <summary>Writes the file.</summary>
    [Description("Writes a file.")]
    [ToolEffect(Destructive = true, Idempotent = true, OpenWorld = false)]
    public string WriteWorkspaceFile([Description("Its path")] string relativePath,
        [Description("Its text")] string content)
    {
        File.WriteAllText(Path.Combine(workspaceRoot, relativePath), content);
        return $"wrote {relativePath}";
    }
}

/// <summary>The fake python toolset.</summary>
public sealed class FakePythonTools
{
    /// <summary>Pretends to run.</summary>
    [Description("Runs Python.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string PythonRun() => "ran";
}

/// <summary>The fake powershell toolset.</summary>
public sealed class FakePowerShellTools
{
    /// <summary>Pretends to run.</summary>
    [Description("Runs PowerShell.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string PowerShellRun() => "ran";
}

/// <summary>The fake bash toolset.</summary>
public sealed class FakeBashTools
{
    /// <summary>Pretends to run.</summary>
    [Description("Runs bash.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string BashRun() => "ran";
}

/// <summary>The fake web toolset.</summary>
public sealed class FakeWebTools
{
    /// <summary>Pretends to fetch.</summary>
    [Description("Fetches a page.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = true)]
    public string FetchUrl([Description("Its address")] string url) => $"the page at {url}";

    /// <summary>Pretends to render, as a second tool a lookup agent can be handed.</summary>
    [Description("Reads a page a browser has to draw.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = true)]
    public string ReadRenderedPage([Description("Its address")] string url) => $"the drawn page at {url}";
}

/// <summary>The fake calculator toolset.</summary>
public sealed class FakeCalculatorTools
{
    /// <summary>Pretends to work a sum out.</summary>
    [Description("Works a sum out.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string Calculate([Description("The sum")] string expression) => $"the answer to {expression}";
}
