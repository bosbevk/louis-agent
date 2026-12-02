using System.Reflection;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Packs.Files.Documents;

namespace LouisAgent.Packs.Files.Tests;

/// <summary>
/// The files pack's tools say what they do to the workspace: a delete or a whole-file write destroys what was there, a
/// read changes nothing, and none reaches outside the machine, so an approval policy asks before the first and never
/// for the second.
/// </summary>
public class FilesEffectsTests
{
    /// <summary>
    /// The effect a files tool declares, read from its method; a missing one fails with the tool's name.
    /// </summary>
    private static ToolEffectAttribute EffectOf(Type tools, string name)
    {
        var effect = tools.GetMethod(name)!.GetCustomAttribute<ToolEffectAttribute>();
        Assert.That(effect, Is.Not.Null, $"{name} declares no effect");
        return effect!;
    }

    /// <summary>
    /// The tools that can destroy what was there: the deletes, and a write that replaces a whole file.
    /// </summary>
    [TestCase(typeof(WorkspaceOrganiseTools), nameof(WorkspaceOrganiseTools.DeleteFile))]
    [TestCase(typeof(WorkspaceOrganiseTools), nameof(WorkspaceOrganiseTools.DeleteDirectory))]
    [TestCase(typeof(WorkspaceFileTools), nameof(WorkspaceFileTools.WriteWorkspaceFile))]
    public void ADeleteOrAWholeFileWrite_IsDestructive(Type tools, string name)
    {
        var effect = EffectOf(tools, name);

        Assert.Multiple(() =>
        {
            Assert.That(effect.ReadOnly, Is.False);
            Assert.That(effect.Destructive, Is.True);
            Assert.That(effect.OpenWorld, Is.False, "the workspace is on this machine");
        });
    }

    /// <summary>The tools that only read the workspace or a document in it.</summary>
    [TestCase(typeof(WorkspaceFileTools), nameof(WorkspaceFileTools.ReadWorkspaceFile))]
    [TestCase(typeof(WorkspaceSearchTools), nameof(WorkspaceSearchTools.SearchWorkspace))]
    [TestCase(typeof(DocumentTools), nameof(DocumentTools.ReadDocument))]
    public void ARead_IsReadOnly(Type tools, string name)
    {
        var effect = EffectOf(tools, name);

        Assert.Multiple(() =>
        {
            Assert.That(effect.ReadOnly, Is.True);
            Assert.That(effect.OpenWorld, Is.False);
        });
    }

    /// <summary>An append adds to a file and destroys nothing, but a second call adds again.</summary>
    [Test]
    public void AnAppend_AddsWithoutDestroying_AndIsNotIdempotent()
    {
        var effect = EffectOf(typeof(WorkspaceFileTools), nameof(WorkspaceFileTools.AppendToFile));

        Assert.Multiple(() =>
        {
            Assert.That(effect.Destructive, Is.False);
            Assert.That(effect.Idempotent, Is.False);
        });
    }
}
