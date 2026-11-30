using System.Reflection;
using LouisAgent.Composition.Tools;

namespace LouisAgent.Packs.Git.Tests;

/// <summary>
/// The git pack's tools say what they do to the world: what reaches a remote is open-world, what throws work away or
/// rewrites history is destructive, and what only reads changes nothing, so an approval policy asks before a push or a
/// hard reset and never before a status.
/// </summary>
public class GitEffectsTests
{
    /// <summary>The effect a git tool declares, read from its method.</summary>
    private static ToolEffectAttribute EffectOf(Type tools, string name) =>
        tools.GetMethod(name)!.GetCustomAttribute<ToolEffectAttribute>()!;

    /// <summary>The tools that reach a remote, and so leave the machine.</summary>
    [TestCase(nameof(GitRemoteTools.Push))]
    [TestCase(nameof(GitRemoteTools.Pull))]
    [TestCase(nameof(GitRemoteTools.Fetch))]
    public void WhatReachesARemote_IsOpenWorld(string name) =>
        Assert.That(EffectOf(typeof(GitRemoteTools), name).OpenWorld, Is.True);

    /// <summary>A push may force, so it can overwrite the remote's history.</summary>
    [Test]
    public void APush_IsDestructive() =>
        Assert.That(EffectOf(typeof(GitRemoteTools), nameof(GitRemoteTools.Push)).Destructive, Is.True);

    /// <summary>The tools that throw work away or rewrite history.</summary>
    [TestCase(typeof(GitChangeTools), nameof(GitChangeTools.ResetHard))]
    [TestCase(typeof(GitChangeTools), nameof(GitChangeTools.DiscardUnstaged))]
    [TestCase(typeof(GitChangeTools), nameof(GitChangeTools.AmendCommit))]
    [TestCase(typeof(GitBranchTools), nameof(GitBranchTools.DeleteBranch))]
    [TestCase(typeof(GitBranchTools), nameof(GitBranchTools.Rebase))]
    public void WhatThrowsWorkAwayOrRewritesHistory_IsDestructive(Type tools, string name) =>
        Assert.That(EffectOf(tools, name).Destructive, Is.True);

    /// <summary>The tools that only read the repository on this machine.</summary>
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
}
