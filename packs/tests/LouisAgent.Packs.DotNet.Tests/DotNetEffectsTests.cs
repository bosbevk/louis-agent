using System.Reflection;
using LouisAgent.Abstractions.Tools;

namespace LouisAgent.Packs.DotNet.Tests;

/// <summary>
/// The .NET pack's tools say what they do to the world. Each one that starts <c>dotnet</c> counts as destructive and
/// open-world, since a build, a test or a restore runs code and reaches package feeds; listing the projects only reads
/// the workspace.
/// </summary>
public class DotNetEffectsTests
{
    /// <summary>
    /// The effect a .NET tool declares, read from its method; a missing one fails with the tool's name.
    /// </summary>
    private static ToolEffectAttribute EffectOf(string name)
    {
        var effect = typeof(DotNetTools).GetMethod(name)!.GetCustomAttribute<ToolEffectAttribute>();
        Assert.That(effect, Is.Not.Null, $"{name} declares no effect");
        return effect!;
    }

    /// <summary>The tools that start a process.</summary>
    [TestCase(nameof(DotNetTools.DotNetBuild))]
    [TestCase(nameof(DotNetTools.DotNetTest))]
    [TestCase(nameof(DotNetTools.DotNetRun))]
    [TestCase(nameof(DotNetTools.DotNetAddPackage))]
    [TestCase(nameof(DotNetTools.DotNetSdkInfo))]
    public void AToolThatStartsAProcess_IsDestructive_AndOpenWorld(string name)
    {
        var effect = EffectOf(name);

        Assert.Multiple(() =>
        {
            Assert.That(effect.ReadOnly, Is.False);
            Assert.That(effect.Destructive, Is.True);
            Assert.That(effect.OpenWorld, Is.True);
        });
    }

    /// <summary>Listing the projects only reads the workspace's files.</summary>
    [Test]
    public void ListingTheProjects_IsReadOnly_AndClosedWorld()
    {
        var effect = EffectOf(nameof(DotNetTools.DotNetListProjects));

        Assert.Multiple(() =>
        {
            Assert.That(effect.ReadOnly, Is.True);
            Assert.That(effect.OpenWorld, Is.False);
        });
    }
}
