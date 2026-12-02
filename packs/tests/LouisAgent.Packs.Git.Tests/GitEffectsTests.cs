using System.Reflection;
using LouisAgent.Abstractions.Tools;

namespace LouisAgent.Packs.Git.Tests;

/// <summary>
/// The git pack's tools say what they do to the world. A git command that writes fires the repository's hooks, code
/// the workspace holds, so every write is destructive and open-world; the reads take no optional lock and fire none,
/// so they stay read-only and closed-world. An approval policy then asks before a commit or a push and never before a
/// status.
/// </summary>
public class GitEffectsTests
{
    /// <summary>The git pack's five tool classes.</summary>
    private static readonly Type[] ToolClasses =
    [
        typeof(GitBranchTools), typeof(GitChangeTools), typeof(GitConfigTools), typeof(GitHistoryTools),
        typeof(GitRemoteTools),
    ];

    /// <summary>Every git tool is a read or a write, and each kind says so in full.</summary>
    [Test]
    public void EveryGitTool_IsAClosedWorldRead_OrADestructiveOpenWorldWrite()
    {
        var neither = ToolClasses
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(method => method.GetCustomAttribute<ToolEffectAttribute>() is not { } effect || !IsReadOrWrite(effect))
            .Select(method => method.Name);

        Assert.That(neither, Is.Empty);
    }

    /// <summary>The tools that write, and so fire the repository's hooks.</summary>
    [TestCase(typeof(GitChangeTools), nameof(GitChangeTools.Commit))]
    [TestCase(typeof(GitChangeTools), nameof(GitChangeTools.Stage))]
    [TestCase(typeof(GitBranchTools), nameof(GitBranchTools.SwitchBranch))]
    [TestCase(typeof(GitChangeTools), nameof(GitChangeTools.ResetHard))]
    [TestCase(typeof(GitRemoteTools), nameof(GitRemoteTools.Push))]
    [TestCase(typeof(GitRemoteTools), nameof(GitRemoteTools.Pull))]
    public void AWrite_IsDestructive_AndOpenWorld(Type tools, string name)
    {
        var effect = EffectOf(tools, name);

        Assert.Multiple(() =>
        {
            Assert.That(effect.Destructive, Is.True);
            Assert.That(effect.OpenWorld, Is.True);
        });
    }

    /// <summary>The tools that only read the repository, with no optional lock and so no hook.</summary>
    [TestCase(typeof(GitChangeTools), nameof(GitChangeTools.GetStatus))]
    [TestCase(typeof(GitHistoryTools), nameof(GitHistoryTools.GetLog))]
    [TestCase(typeof(GitChangeTools), nameof(GitChangeTools.DiffStaged))]
    public void ARead_IsReadOnly_AndClosedWorld(Type tools, string name)
    {
        var effect = EffectOf(tools, name);

        Assert.Multiple(() =>
        {
            Assert.That(effect.ReadOnly, Is.True);
            Assert.That(effect.OpenWorld, Is.False);
        });
    }

    /// <summary>
    /// The effect a git tool declares, read from its method; a missing one fails with the tool's name.
    /// </summary>
    private static ToolEffectAttribute EffectOf(Type tools, string name)
    {
        var effect = tools.GetMethod(name)!.GetCustomAttribute<ToolEffectAttribute>();
        Assert.That(effect, Is.Not.Null, $"{name} declares no effect");
        return effect!;
    }

    /// <summary>A read changes nothing and stays on the machine; a write may destroy and reach out.</summary>
    private static bool IsReadOrWrite(ToolEffectAttribute effect) =>
        effect is { ReadOnly: true, OpenWorld: false } or { ReadOnly: false, Destructive: true, OpenWorld: true };
}
