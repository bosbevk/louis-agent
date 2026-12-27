using LouisAgent.Testing.Secrets;

namespace LouisAgent.Site.IntegrationTests.Deploy;

/// <summary>Holds that a script run in a throwaway clone can't find the developer's Azure sign-in.</summary>
[Category("Integration")]
public class StackCloneTests
{
    /// <summary>az keeps its sign-in where <c>AZURE_CONFIG_DIR</c> says, so a run is told a folder of the clone.</summary>
    [Test]
    public void ARun_FindsAzuresSettings_InsideTheClone()
    {
        using var clone = StackClone.Create();

        var run = clone.Run("pwsh", ["-NoProfile", "-NonInteractive", "-Command", "$env:AZURE_CONFIG_DIR"]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(run.Output.Trim(), Is.EqualTo(Path.Combine(clone.Home, ".azure")));
        });
    }
}
