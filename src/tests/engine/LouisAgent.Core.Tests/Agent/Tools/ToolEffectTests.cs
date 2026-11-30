using LouisAgent.Composition.Tools;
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
