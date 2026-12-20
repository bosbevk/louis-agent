using System.Text.RegularExpressions;
using LouisAgent.Testing.Packs;

namespace LouisAgent.Core.Mcp.Tests;

/// <summary>
/// A server's tool has one name for the model, the server's name, an underscore, then the tool's own, made in one
/// place and held to the one rule every provider and MCP client takes.
/// </summary>
public class ServerToolNameTests
{
    /// <summary>The server's name and the tool's own make the one shape.</summary>
    [TestCase("gate", "look", "gate_look")]
    [TestCase("camera-2", "set_pan", "camera-2_set_pan")]
    public void OfAServerAndATool_IsTheServersNameAnUnderscoreAndTheTool(string server, string tool, string name) =>
        Assert.That(ServerToolName.Of(server, tool), Is.EqualTo(name));

    /// <summary>The tool that reads a server's links is named for the server, as its own tools are.</summary>
    [TestCase("gate", "gate_read_link")]
    [TestCase("camera-2", "camera-2_read_link")]
    public void TheLinkReaderOfAServer_IsItsNameAndReadLink(string server, string name) =>
        Assert.That(ServerToolName.LinkReaderOf(server), Is.EqualTo(name));

    /// <summary>A name is accepted exactly when it matches the rule a pack's tool names are held to.</summary>
    [TestCase("gate_look")]
    [TestCase("a")]
    [TestCase("gate-look_2")]
    [TestCase("gate.look")]
    [TestCase("gate look")]
    [TestCase("gate_regardé")]
    [TestCase("")]
    [TestCase("gate_")]
    public void AName_IsAccepted_OnlyWhenThePacksRuleTakesIt(string name) =>
        Assert.That(ServerToolName.IsAccepted(name), Is.EqualTo(Regex.IsMatch(name, PackConvertibility.NameRule)));

    /// <summary>The longest name is 64 characters, and one more is refused.</summary>
    [Test]
    public void TheLongestName_Is64Characters()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ServerToolName.IsAccepted(new string('x', 64)), Is.True);
            Assert.That(ServerToolName.IsAccepted(new string('x', 65)), Is.False);
            Assert.That(ServerToolName.LongestName, Is.EqualTo(64));
        });
    }

    /// <summary>A server's name is accepted when it is lowercase letters, digits and dashes only.</summary>
    [TestCase("gate", true)]
    [TestCase("camera-2", true)]
    [TestCase("Gate", false)]
    [TestCase("my_server", false)]
    [TestCase("", false)]
    [TestCase("gâte", false)]
    public void AServerName_IsLowercaseLettersDigitsAndDashes(string server, bool accepted) =>
        Assert.That(ServerToolName.IsServerName(server), Is.EqualTo(accepted));
}
