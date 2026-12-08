using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Agent.EngineTools.Skills;
using LouisAgent.Core.Agent.Tools;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Tools;

/// <summary>
/// A tool's effect is read from its method as MCP's four hints, a tool that declares nothing is destructive and
/// open-world, and a function that carries no effect reads the same.
/// </summary>
public class ToolEffectTests
{
    /// <summary>The defaults, said once: what a tool with no declaration is.</summary>
    [Test]
    public void ATool_ThatDeclaresNothing_IsDestructiveAndOpenWorld()
    {
        var effect = ToolEffect.Of(typeof(SampleTools).GetMethod(nameof(SampleTools.Undeclared))!);

        Assert.That(effect, Is.EqualTo(new ToolEffect(ReadOnly: false, Destructive: true, Idempotent: false,
            OpenWorld: true)));
    }

    /// <summary>A bare attribute keeps MCP's defaults, the same as no attribute.</summary>
    [Test]
    public void ABareDeclaration_KeepsMcpsDefaults() =>
        Assert.That(ToolEffect.Of(typeof(SampleTools).GetMethod(nameof(SampleTools.Bare))!),
            Is.EqualTo(ToolEffect.Undeclared));

    /// <summary>A read declared as one reads read-only, never destructive, and closed-world when it says so.</summary>
    [Test]
    public void ARead_IsReadOnly_AndNeverDestructive()
    {
        var effect = ToolEffect.Of(typeof(SampleTools).GetMethod(nameof(SampleTools.Read))!);

        Assert.That(effect, Is.EqualTo(new ToolEffect(ReadOnly: true, Destructive: false, Idempotent: true,
            OpenWorld: false)));
    }

    /// <summary>A function that carries no effect, one made from no method of ours, reads as undeclared.</summary>
    [Test]
    public void AFunction_WithNoEffect_ReadsAsUndeclared()
    {
        var function = AIFunctionFactory.Create(() => "made elsewhere", "Elsewhere");

        Assert.That(ToolEffect.Of(function), Is.EqualTo(ToolEffect.Undeclared));
    }

    /// <summary>
    /// A pack's tool, made into its function as the catalogue makes it, carries the effect its method declares.
    /// </summary>
    [Test]
    public void ACataloguesTool_CarriesTheEffectItsMethodDeclares()
    {
        var function = AgentCatalog.FunctionOf(typeof(SampleTools).GetMethod(nameof(SampleTools.Read))!,
            _ => new SampleTools());

        Assert.That(ToolEffect.Of(function), Is.EqualTo(new ToolEffect(ReadOnly: true, Destructive: false,
            Idempotent: true, OpenWorld: false)));
    }

    /// <summary>
    /// A tool whose method declares nothing is refused when its function is made, naming the tool and its class, so
    /// no host runs a tool whose effect no one said.
    /// </summary>
    [Test]
    public void AnUndeclaredMethod_IsRefused_NamingTheToolAndItsClass() =>
        Assert.That(() => AgentCatalog.FunctionOf(typeof(SampleTools).GetMethod(nameof(SampleTools.Undeclared))!,
                _ => new SampleTools()),
            Throws.InvalidOperationException.With.Message.Contains("'Undeclared'")
                .And.Message.Contains(typeof(SampleTools).FullName!));

    /// <summary>
    /// A function another wraps, as the skill door is wrapped to list the skills, carries the same effect: a reader
    /// asks whatever function it is given.
    /// </summary>
    [Test]
    public void TheEffect_SurvivesADecoratedFunction()
    {
        var door = AgentCatalog.FunctionOf(typeof(SampleTools).GetMethod(nameof(SampleTools.Read))!,
            _ => new SampleTools());

        var listed = new ListedSkillsFunction(door, () => "the skills");

        Assert.That(ToolEffect.Of(listed), Is.EqualTo(ToolEffect.Of(door)));
    }

    /// <summary>The key the effect sits under is named for its type, so no other part's key can take it.</summary>
    [Test]
    public void TheKey_IsNamedForTheType() =>
        Assert.That(ToolEffect.Key, Is.EqualTo(typeof(ToolEffect).FullName));

    /// <summary>Tools with each kind of declaration, for the tests to read.</summary>
    private sealed class SampleTools
    {
        /// <summary>Declares nothing.</summary>
        public string Undeclared() => "";

        /// <summary>Declares the attribute with no hint set.</summary>
        [ToolEffect]
        public string Bare() => "";

        /// <summary>A read that says so, leaving the destructive hint at its default.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string Read() => "";
    }
}
