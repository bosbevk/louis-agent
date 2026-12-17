using System.Text.Json;
using LouisAgent.Abstractions.Tools.Scripts;
using LouisAgent.Core.Agent.EngineTools.Skills;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Headers.Agent.Door;
using LouisAgent.Core.Prompting.Headers.Agent.Drafting;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;
using LouisAgent.Core.Prompting.Headers.Agent.Running;
using LouisAgent.Testing.Audit;
using LouisAgent.Testing.Stopping;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.IntegrationTests.Prompting.Headers.Agent.Running;

/// <summary>
/// Stopping a call stops the skill's script it runs, whether the skill is used or a draft of one is being proved, and
/// a draft that was stopped isn't kept.
/// </summary>
[Category("Integration")]
public class StoppedSkillCallTests
{
    /// <summary>Longer than any test waits, in seconds, so a script that ends was stopped.</summary>
    private const int LongRun = 30;

    private const string Name = "keep-ticking";

    /// <summary>The interpreters this machine has, none named by a host.</summary>
    private static readonly ScriptInterpreters MachinesOwn = new();

    private static readonly JsonElement NoArguments = Json("{}");

    private string _root = "";
    private TickFile _ticks = null!;

    /// <summary>A workspace of the test's own, where a script ticks, and a skills folder beside it.</summary>
    [SetUp]
    public void MakeTheFolders()
    {
        _root = Directory.CreateTempSubdirectory("stopped-skill-").FullName;
        Directory.CreateDirectory(Workspace);
        Directory.CreateDirectory(Skills);
        _ticks = new TickFile(Workspace);
    }

    /// <summary>The folders go with the test, unless a script that wasn't stopped still holds them.</summary>
    [TearDown]
    public void RemoveTheFolders()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception held) when (held is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>A bash skill stops with its call.</summary>
    [Test]
    public async Task ABashSkill_StopsWithItsCall()
    {
        RequireBash();
        Approve("run.sh", TickFile.BashLoop(LongRun));

        await AssertTheScriptStops(Use(), UseArguments());
    }

    /// <summary>A PowerShell skill stops with its call.</summary>
    [Test]
    public async Task APowerShellSkill_StopsWithItsCall()
    {
        Outside.Tool(new PowerShellRunner(_root, MachinesOwn).ResolveInterpreter() is not null,
            "PowerShell is not installed");
        Approve("run.ps1", TickFile.PowerShellLoop(LongRun));

        await AssertTheScriptStops(Use(), UseArguments());
    }

    /// <summary>A Python skill stops with its call.</summary>
    [Test]
    public async Task APythonSkill_StopsWithItsCall()
    {
        Outside.Tool(new PythonRunner(_root, MachinesOwn).ResolveInterpreter() is not null, "Python is not installed");
        Approve("run.py", TickFile.PythonLoop(LongRun));

        await AssertTheScriptStops(Use(), UseArguments());
    }

    /// <summary>A skill stopped half way may have changed something first, so its outcome is unknown.</summary>
    [Test]
    public async Task AStoppedSkill_IsAuditedAsUnknown()
    {
        RequireBash();
        Approve("run.sh", TickFile.BashLoop(LongRun));
        var sink = new InMemoryAuditSink();

        await AssertTheScriptStops(StartedCall.Audited(Use(), sink), UseArguments());

        Assert.That(sink.Records.Select(record => record.Outcome),
            Is.EqualTo(new AuditOutcome?[] { null, AuditOutcome.Unknown }));
    }

    /// <summary>A draft stopped while its example runs is not kept, and the folder it was proved in is gone.</summary>
    [Test]
    public async Task AStoppedDraft_LeavesNothing()
    {
        RequireBash();

        await AssertTheScriptStops(Create(), DraftArguments(TickFile.BashLoop(LongRun)));

        Assert.That(FilesIn(Drafts), Is.Empty);
        Assert.That(StagingFolders(), Is.Empty);
    }

    /// <summary>A draft already waiting stays as it was when one of its name is stopped.</summary>
    [Test]
    public async Task AStoppedReplacement_LeavesTheWaitingDraft()
    {
        RequireBash();
        await Create().InvokeAsync(DraftArguments("echo first"));
        var waiting = FilesIn(Drafts);

        await AssertTheScriptStops(Create(), DraftArguments(TickFile.BashLoop(LongRun)));

        Assert.That(waiting, Is.Not.Empty, "the first draft was kept");
        Assert.That(FilesIn(Drafts), Is.EqualTo(waiting));
        Assert.That(StagingFolders(), Is.Empty);
    }

    /// <summary>A skill used by a call that was already stopped runs no script.</summary>
    [Test]
    public void ASkillWhoseCallWasAlreadyStopped_RunsNothing()
    {
        RequireBash();
        Approve("run.sh", "touch mark");

        Assert.That(async () => await Use().InvokeAsync(UseArguments(), new CancellationToken(canceled: true)),
            Throws.InstanceOf<OperationCanceledException>());
        Assert.That(File.Exists(Path.Combine(Workspace, "mark")), Is.False, "the script ran");
    }

    /// <summary>A draft whose call was already stopped runs no script and is not kept.</summary>
    [Test]
    public void ADraftWhoseCallWasAlreadyStopped_RunsNothing()
    {
        RequireBash();
        var draft = DraftArguments("touch mark; echo marked");

        Assert.That(async () => await Create().InvokeAsync(draft, new CancellationToken(canceled: true)),
            Throws.InstanceOf<OperationCanceledException>());
        Assert.That(File.Exists(Path.Combine(Workspace, "mark")), Is.False, "the script ran");
        Assert.That(FilesIn(Drafts), Is.Empty);
    }

    /// <summary>Starts the call, stops it once its script ticks, and checks that it ticks no more.</summary>
    private async Task AssertTheScriptStops(AIFunction function, AIFunctionArguments arguments)
    {
        using var call = new StartedCall(function, arguments);
        await _ticks.WaitForFirstTickAsync();

        await call.AssertStopsAsync();

        Assert.That(await _ticks.IsGrowingAsync(), Is.False, "the script still runs");
    }

    /// <summary>The tool that uses a skill, over this test's folders.</summary>
    private AIFunction Use()
    {
        var door = new SkillDoor(SkillLibrary.Read(Skills, Runner), Runner);
        return StartedCall.FunctionOf(new SkillDoorTools(() => door), nameof(SkillDoorTools.UseSkill));
    }

    /// <summary>The tool that makes a skill, over this test's folders.</summary>
    private AIFunction Create()
    {
        var library = SkillLibrary.Read(Skills, Runner);
        return StartedCall.FunctionOf(new SkillMakingTools(() => library), nameof(SkillMakingTools.CreateSkill));
    }

    /// <summary>A call that runs the skill, which takes nothing.</summary>
    private static AIFunctionArguments UseArguments() => new()
    {
        ["name"] = Name,
        ["arguments"] = NoArguments
    };

    /// <summary>A call that drafts the skill with this bash script.</summary>
    private static AIFunctionArguments DraftArguments(string script) => new()
    {
        ["draft"] = new SkillDraft(Name, SkillFile("run.sh"), Parameters, $"{script}\n", NoArguments)
    };

    /// <summary>Puts the skill in the skills folder as an approved one, with this script.</summary>
    private void Approve(string file, string script)
    {
        string folder = Path.Combine(Skills, Name);
        Directory.CreateDirectory(Path.Combine(folder, "scripts"));
        File.WriteAllText(Path.Combine(folder, "scripts", file), $"{script}\n");
        File.WriteAllText(Path.Combine(folder, "SKILL.md"), SkillFile(file));
        File.WriteAllText(Path.Combine(folder, "parameters.schema.json"), Parameters.GetRawText());
    }

    /// <summary>The skill's <c>SKILL.md</c>, naming this script.</summary>
    private static string SkillFile(string script) =>
        $"---\nname: {Name}\ndescription: Ticks.\nmetadata:\n  script: scripts/{script}\n---\nRun it.\n";

    /// <summary>The skill takes nothing.</summary>
    private static readonly JsonElement Parameters = Json("""{ "type": "object", "properties": {} }""");

    /// <summary>Every file under a folder with what it holds, the folders drafts are proved in left out.</summary>
    private static Dictionary<string, string> FilesIn(string folder) =>
        !Directory.Exists(folder)
            ? []
            : Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Where(file => !file.Contains(".staging", StringComparison.Ordinal))
                .ToDictionary(file => Path.GetRelativePath(folder, file), File.ReadAllText);

    /// <summary>The folders a draft or a run left where each is put aside.</summary>
    private string[] StagingFolders()
    {
        string staging = Path.Combine(Drafts, ".staging");
        return Directory.Exists(staging) ? Directory.GetFileSystemEntries(staging) : [];
    }

    /// <summary>Skips the test where there is no bash.</summary>
    private static void RequireBash() =>
        Outside.Tool(BashRunner.FindBash(null) is not null, "bash is not installed");

    /// <summary>Core's own script runners, over the workspace.</summary>
    private SkillRunner Runner => SkillRunner.For(Workspace, MachinesOwn, new HostLimits());

    /// <summary>Where a skill's script runs.</summary>
    private string Workspace => Path.Combine(_root, "workspace");

    /// <summary>The skills folder.</summary>
    private string Skills => Path.Combine(_root, "library");

    /// <summary>Where a draft waits.</summary>
    private string Drafts => Path.Combine(Skills, "drafts");

    /// <summary>JSON as the model sends it.</summary>
    private static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement;
}
