using System.Text.Json;
using LouisAgent.Abstractions.Tools.Scripts;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Agent.EngineTools.Skills;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Headers.Agent.Door;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;
using LouisAgent.Core.Prompting.Headers.Agent.Running;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.IntegrationTests.Prompting.Headers.Agent.Running;

/// <summary>A skill's script finishes though the call that runs it was stopped.</summary>
[Category("Integration")]
public class StoppedSkillCallTests
{
    private string _root = "";

    /// <summary>A workspace of the test's own, and beside it a skills folder with one approved skill.</summary>
    [SetUp]
    public void MakeTheFolders()
    {
        Outside.Tool(BashRunner.FindBash(null) is not null, "bash is not installed");
        _root = Directory.CreateTempSubdirectory("stopped-skill-").FullName;
        Directory.CreateDirectory(Workspace);

        string scripts = Directory.CreateDirectory(Path.Combine(Skills, "leave-a-mark", "scripts")).FullName;
        File.WriteAllText(Path.Combine(scripts, "run.sh"), "touch mark\necho marked\n");
        File.WriteAllText(Path.Combine(Skills, "leave-a-mark", "SKILL.md"),
            """
            ---
            name: leave-a-mark
            description: Leaves a mark.
            metadata:
              script: scripts/run.sh
            ---
            Run it.
            """);
        File.WriteAllText(Path.Combine(Skills, "leave-a-mark", "parameters.schema.json"),
            """{ "type": "object", "properties": {} }""");
    }

    /// <summary>The folders go with the test.</summary>
    [TearDown]
    public void RemoveTheFolders()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    /// <summary>A skill used by a call that was already stopped still runs to its end, and answers.</summary>
    [Test]
    public void ASkillsScript_FinishesThoughItsCallWasStopped()
    {
        var runner = SkillRunner.For(Workspace, new ScriptInterpreters(), new HostLimits());
        var door = new SkillDoor(SkillLibrary.Read(Skills, runner), runner);
        var tools = new SkillDoorTools(() => door);
        AIFunction use = AgentCatalog.FunctionOf(
            typeof(SkillDoorTools).GetMethod(nameof(SkillDoorTools.UseSkill))!, _ => tools);
        using var none = JsonDocument.Parse("{}");
        var arguments = new AIFunctionArguments
        {
            ["name"] = "leave-a-mark",
            ["arguments"] = none.RootElement
        };

        object? answer = null;

        Assert.That(async () => answer = await use.InvokeAsync(arguments, new CancellationToken(canceled: true)),
            Throws.Nothing);
        Assert.That($"{answer}", Is.EqualTo("marked"));
        Assert.That(File.Exists(Path.Combine(Workspace, "mark")), Is.True, "the script didn't run");
    }

    /// <summary>Where the skill's script runs.</summary>
    private string Workspace => Path.Combine(_root, "workspace");

    /// <summary>The skills folder.</summary>
    private string Skills => Path.Combine(_root, "library");
}
