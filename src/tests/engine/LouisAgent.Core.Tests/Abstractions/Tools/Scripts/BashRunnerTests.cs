using LouisAgent.Abstractions.Tools.Scripts;

namespace LouisAgent.Core.Tests.Abstractions.Tools.Scripts;

/// <summary>The bash a script runs with: the host's own when it names one that is there, else one found here.</summary>
public class BashRunnerTests
{
    /// <summary>A bash the host names, and that exists, is the one used.</summary>
    [Test]
    public void ABashTheHostNames_IsTheOneUsed()
    {
        string named = Path.GetTempFileName();
        try
        {
            Assert.That(BashRunner.FindBash(named), Is.EqualTo(named));
        }
        finally
        {
            File.Delete(named);
        }
    }

    /// <summary>A bash the host names that isn't there is passed over, never started.</summary>
    [Test]
    public void ABashThatIsntThere_IsPassedOver() =>
        Assert.That(BashRunner.FindBash(Path.Combine(Path.GetTempPath(), $"no-bash-{Guid.NewGuid():N}")),
            Is.EqualTo(BashRunner.FindBash(null)));
}
