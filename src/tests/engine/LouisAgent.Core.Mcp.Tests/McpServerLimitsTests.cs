namespace LouisAgent.Core.Mcp.Tests;

/// <summary>The limits' defaults stand in one place, the limits' own properties.</summary>
public class McpServerLimitsTests
{
    /// <summary>Connecting takes 5 seconds, listing 10, a call 30, asking again 30, listing again 5 minutes, and a reply 1 MB.</summary>
    [Test]
    public void TheDefaults_AreTheOnesTheSettingsDocument()
    {
        var limits = new McpServerLimits();

        Assert.Multiple(() =>
        {
            Assert.That(limits.ConnectTimeout, Is.EqualTo(TimeSpan.FromSeconds(5)));
            Assert.That(limits.ListTimeout, Is.EqualTo(TimeSpan.FromSeconds(10)));
            Assert.That(limits.CallTimeout, Is.EqualTo(TimeSpan.FromSeconds(30)));
            Assert.That(limits.AskAgainEvery, Is.EqualTo(TimeSpan.FromSeconds(30)));
            Assert.That(limits.ListAgainEvery, Is.EqualTo(TimeSpan.FromMinutes(5)));
            Assert.That(limits.ReplyBytes, Is.EqualTo(1048576));
        });
    }

    /// <summary>The limits sit in the host's servers section.</summary>
    [Test]
    public void TheLimits_SitInTheServersSection() =>
        Assert.That(McpServerLimits.Section, Is.EqualTo("McpServers:Limits"));
}
