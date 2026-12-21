using LouisAgent.Core.Mcp.Config;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Mcp.Tests.Config.Credentials;

/// <summary>
/// A pin that can't be read, or one set for an address that shows no certificate, stops the start, each naming its full
/// key, and no message repeats what a person wrote.
/// </summary>
public class ServerPinChecksTests
{
    private const string Written = "9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08";

    /// <summary>The key of one setting of the server called <c>gate</c>.</summary>
    private static string Gate(string setting) => McpServersOptions.KeyOf("gate", setting);

    /// <summary>A server at an https address with these pins.</summary>
    private static McpServerOptions Pinned(string address, params string[] pins) =>
        new()
        {
            Address = address,
            Tools = ["look"],
            Pins = [.. pins]
        };

    /// <summary>The refusals the servers' checks give for this one server called <c>gate</c>.</summary>
    private static List<string> Refusals(McpServerOptions server)
    {
        var options =
            new McpServersOptions { Servers = new Dictionary<string, McpServerOptions> { ["gate"] = server } };
        var checks = new McpServersChecks(Options.Create(new McpServerLimits()));
        return checks.Validate(null, options).Failures?.ToList() ?? [];
    }

    /// <summary>
    /// A pin as 64 hex characters, in capitals or with space around it, an https server with none, start.
    /// </summary>
    [Test]
    public void APinThatReads_AndNoPin_Start()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Refusals(Pinned("https://example.com/mcp", Written, $"  {Written.ToUpperInvariant()} ")),
                Is.Empty);
            Assert.That(Refusals(Pinned("https://example.com/mcp")), Is.Empty);
            Assert.That(Refusals(Pinned("http://127.0.0.1:5100/mcp")), Is.Empty);
        });
    }

    /// <summary>A pin that doesn't read is refused, naming the key of its place and never repeating it.</summary>
    [TestCase("abc")]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("9f:86:d0:81:88:4c:7d:65:9a:2f:ea:a0:c5:5a:d0:15:a3:bf:4f:1b:2b:0b:82:2c:d1:5d:6c:15:b0:f0:0a:08")]
    [TestCase("n4bQgYhMfWWaL+gf3kHDcWuK6NCzBTwn1WRW7Y3rPLU=")]
    public void APinThatDoesNotRead_IsRefused_NamingItsKey(string pin)
    {
        List<string> refusals = Refusals(Pinned("https://example.com/mcp", Written, pin));

        Assert.Multiple(() =>
        {
            Assert.That(refusals, Has.One.Contains($"{Gate("Pins:1")} isn't a pin"));
            Assert.That(refusals, Has.Count.EqualTo(1));
            Assert.That(string.Concat(refusals), pin.Trim() == "" ? Is.Not.Null : Does.Not.Contain(pin));
        });
    }

    /// <summary>A pin on a plain http address is refused, even to this machine, naming the key of the pins.</summary>
    [TestCase("http://127.0.0.1:5100/mcp")]
    [TestCase("http://localhost/mcp")]
    public void APinOnPlainHttp_IsRefused_NamingItsKey(string address) =>
        Assert.That(Refusals(Pinned(address, Written)),
            Has.One.Contains($"{Gate("Pins")} is set for an address that is plain http"));

    /// <summary>A pin that doesn't read and one on plain http are each reported, at once.</summary>
    [Test]
    public void APinThatDoesNotRead_OnPlainHttp_IsReportedWithTheOtherMistake() =>
        Assert.That(Refusals(Pinned("http://127.0.0.1:5100/mcp", "abc")), Has.Count.EqualTo(2));

    /// <summary>An address that isn't one is told by its own check alone, not as plain http as well.</summary>
    [Test]
    public void APinOnAnAddressThatIsNoAddress_IsNotToldAsPlainHttp() =>
        Assert.That(string.Concat(Refusals(Pinned("not an address", Written))), Does.Not.Contain("plain http"));
}
