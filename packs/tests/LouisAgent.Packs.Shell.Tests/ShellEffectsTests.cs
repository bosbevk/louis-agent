using System.Reflection;
using LouisAgent.Abstractions.Tools;

namespace LouisAgent.Packs.Shell.Tests;

/// <summary>
/// The shell pack's tools all start a process, and a process can do more than its description says, so every one
/// counts as destructive and open-world, the info probes too.
/// </summary>
public class ShellEffectsTests
{
    /// <summary>Every shell tool, by its class and its method.</summary>
    [TestCase(typeof(BashTools), nameof(BashTools.BashRun))]
    [TestCase(typeof(BashTools), nameof(BashTools.BashInfo))]
    [TestCase(typeof(PowerShellTools), nameof(PowerShellTools.PowerShellRun))]
    [TestCase(typeof(PowerShellTools), nameof(PowerShellTools.PowerShellInfo))]
    [TestCase(typeof(PythonTools), nameof(PythonTools.PythonRun))]
    [TestCase(typeof(PythonTools), nameof(PythonTools.PythonInstallPackages))]
    [TestCase(typeof(PythonTools), nameof(PythonTools.PythonInfo))]
    public void EveryShellTool_IsDestructive_AndOpenWorld(Type tools, string name)
    {
        var effect = tools.GetMethod(name)!.GetCustomAttribute<ToolEffectAttribute>();
        Assert.That(effect, Is.Not.Null, $"{name} declares no effect");

        Assert.Multiple(() =>
        {
            Assert.That(effect!.ReadOnly, Is.False);
            Assert.That(effect.Destructive, Is.True);
            Assert.That(effect.OpenWorld, Is.True);
        });
    }
}
