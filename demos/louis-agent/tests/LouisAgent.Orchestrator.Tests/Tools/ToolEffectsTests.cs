using System.Reflection;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent.Audit;
using LouisAgent.Core.Agent.Audit.Arguments;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Orchestrator.Tools;
using LouisAgent.Orchestrator.Tools.Checks;

namespace LouisAgent.Orchestrator.Tests.Tools;

/// <summary>
/// Every tool the orchestrator gives its engine says what it does to the world, so the engine takes it and the audit
/// record keeps the effect it declared.
/// </summary>
public class ToolEffectsTests
{
    /// <summary>Each of the orchestrator's tools, as the engine finds them, declares its effect.</summary>
    [Test]
    public void EveryTool_DeclaresItsEffect()
    {
        MethodInfo[] tools = [.. ToolsOf(typeof(ServiceTools)), .. ToolsOf(typeof(FixChecks))];

        Assert.Multiple(() =>
        {
            Assert.That(tools.Select(tool => tool.Name), Is.EquivalentTo((string[])
            [
                "CallLouisAgentFix", "EscalateToHuman", "AcknowledgeError", "VerifyFixCommit", "ReplayRequest",
                "RunServiceTests"
            ]));
            Assert.That(tools.Where(tool => tool.GetCustomAttribute<ToolEffectAttribute>() is null)
                .Select(tool => tool.Name), Is.Empty);
        });
    }

    /// <summary>No tool of the orchestrator's keeps any of its arguments readable in the audit.</summary>
    [Test]
    public void NoTool_KeepsAnArgumentReadable()
    {
        MethodInfo[] tools = [.. ToolsOf(typeof(ServiceTools)), .. ToolsOf(typeof(FixChecks))];

        var readable = tools.SelectMany(tool =>
            AuditArgumentRules.Of(AgentCatalog.FunctionOf(tool, _ => null!))!.Readable
                .Select(field => $"{tool.Name}: {field}"));

        Assert.That(readable, Is.Empty);
    }

    /// <summary>A tool class's tools as the engine finds them: the public instance methods it declares.</summary>
    private static IEnumerable<MethodInfo> ToolsOf(Type tools) =>
        tools.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
}
