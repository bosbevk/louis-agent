using System.Reflection;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent.EngineTools.Clock;
using LouisAgent.Core.Delegation.Agents;

namespace LouisAgent.Core.Tests.Agent.EngineTools;

/// <summary>
/// The engine's own tools, the clock, the skills', tool search and the agents', declare what they do to the world as
/// every pack's tools do, so an approval policy never meets a forgotten default in core either.
/// </summary>
public class EveryEngineToolDeclaresItsEffectTests
{
    /// <summary>
    /// Core's tool classes: every class in core with a public method the model reads a description of, by the rule
    /// the engine registers tools by.
    /// </summary>
    private static readonly Type[] ToolClasses =
    [
        .. typeof(ClockTools).Assembly.GetTypes().Where(type => ToolMethods(type).Any(IsDescribed))
    ];

    /// <summary>The search finds the tool classes, so the rule below can't pass on an empty list.</summary>
    [Test]
    public void TheToolClasses_AreFound() =>
        Assert.That(ToolClasses, Is.SupersetOf(new[] { typeof(ClockTools), typeof(AskAgentTools) }));

    /// <summary>Every public method of a core tool class declares its effect.</summary>
    [Test]
    public void EveryEngineTool_DeclaresItsEffect()
    {
        var undeclared = ToolClasses
            .SelectMany(type => ToolMethods(type).Select(method => (type, method)))
            .Where(tool => !tool.method.IsDefined(typeof(ToolEffectAttribute), inherit: true))
            .Select(tool => $"{tool.type.Name}.{tool.method.Name}");

        Assert.That(undeclared, Is.Empty);
    }

    /// <summary>A tool class's own public instance methods, each one a tool.</summary>
    private static IEnumerable<MethodInfo> ToolMethods(Type type) =>
        type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

    /// <summary>A method the model is told about.</summary>
    private static bool IsDescribed(MethodInfo method) =>
        method.IsDefined(typeof(System.ComponentModel.DescriptionAttribute));
}
