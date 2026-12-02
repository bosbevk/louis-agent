using LouisAgent.Core.Config.ToolSearch;
using LouisAgent.Core.Tests.Config.Settings;

namespace LouisAgent.Core.Tests.Config.ToolSearch;

/// <summary>
/// Whether a chat finds its tools by a search, a setting of core's: none given is auto, each mode reads in any case,
/// and a word it doesn't know stops the host at start.
/// </summary>
public class ToolSearchModeTests
{
    /// <summary>None given is auto, and each mode reads in any case.</summary>
    [TestCase(null, ToolSearchMode.Auto)]
    [TestCase("auto", ToolSearchMode.Auto)]
    [TestCase("on", ToolSearchMode.On)]
    [TestCase("OFF", ToolSearchMode.Off)]
    public void ASetting_IsReadAsItsMode(string? setting, ToolSearchMode mode) =>
        Assert.That(BoundSettings.Agent(("ToolSearch", setting)).ToolSearch, Is.EqualTo(mode));

    /// <summary>A word it doesn't know stops the host at start, and the failure names the setting.</summary>
    [Test]
    public void AnUnknownWord_StopsTheStart_NamingTheSetting() =>
        Assert.That(() => BoundSettings.Agent(("ToolSearch", "sometimes")),
            Throws.InstanceOf<InvalidOperationException>().With.Message.Contains("ToolSearch"));
}
