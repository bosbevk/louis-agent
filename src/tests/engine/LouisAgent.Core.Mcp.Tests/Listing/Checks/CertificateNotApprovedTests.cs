using System.Security.Cryptography.X509Certificates;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Connecting.Checks;
using LouisAgent.Core.Mcp.Credentials;
using LouisAgent.Core.Mcp.Listing;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Credentials;
using LouisAgent.Testing.Logging;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Mcp.Tests.Listing.Checks;

/// <summary>
/// A server whose certificate wasn't approved is off in a state of its own, pinned or not, and its reason and the one
/// Warning give the pin it showed, ready to copy, and the setting to write it in, and never its address.
/// </summary>
public class CertificateNotApprovedTests
{
    /// <summary>The pin of the key the server showed.</summary>
    private const string Seen = "9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08";

    /// <summary>The pin of another key.</summary>
    private const string Other = "60303ae22b998861bce3b28f33eec1be758a213c86c93c076dbe9f558c11c752";

    /// <summary>The setting a person writes the server's pins in.</summary>
    private const string PinsKey = "McpServers:Servers:gate:Pins";

    /// <summary>.NET's own failure, which holds the server's address.</summary>
    private static readonly HttpRequestException Failed =
        new(HttpRequestError.SecureConnectionError, "The SSL connection could not be established (127.0.0.1:8443)");

    /// <summary>The server is off, and its reason gives the pin it showed and the setting, and no address.</summary>
    [Test]
    public async Task AKeyNotApproved_PutsTheServerOff_WithThePinSeenAndTheKey()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);
        gate.Take(TestSlot.RightList);

        gate.Slot.Missed(NotApproved(Seen));

        Assert.Multiple(() =>
        {
            Assert.That(gate.Slot.Reason?.IsOff, Is.True);
            Assert.That(gate.Words, Does.Contain(Seen).And.Contain(PinsKey).And.Not.Contain("127.0.0.1"));
        });
    }

    /// <summary>
    /// The Warning is one line, with the pin and the setting, and nothing in the log holds the address.
    /// </summary>
    [Test]
    public async Task TheWarning_IsOne_WithThePinSeenAndTheKey_AndNoAddress()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);

        gate.Slot.Missed(NotApproved(Seen));
        gate.Slot.Missed(NotApproved(Seen));

        IReadOnlyList<string> warnings = gate.LinesFrom(LogLevel.Warning);
        Assert.Multiple(() =>
        {
            Assert.That(warnings, Has.Count.EqualTo(1));
            Assert.That(warnings[0], Does.Contain(Seen).And.Contain(PinsKey));
            Assert.That(string.Join('\n', gate.LinesFrom(LogLevel.Trace)),
                Does.Not.Contain("127.0.0.1").And.Not.Contain("8443"));
        });
    }

    /// <summary>A key that changed is told again, and one that is the same isn't.</summary>
    [Test]
    public async Task AnotherKeySeen_IsToldAgain()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);

        gate.Slot.Missed(NotApproved(Seen));
        gate.Slot.Missed(NotApproved(Other));
        gate.Slot.Missed(NotApproved(Other));

        IReadOnlyList<string> warnings = gate.LinesFrom(LogLevel.Warning);
        Assert.Multiple(() =>
        {
            Assert.That(warnings, Has.Count.EqualTo(2));
            Assert.That(warnings[1], Does.Contain(Other));
            Assert.That(gate.Words, Does.Contain(Other).And.Not.Contain(Seen));
        });
    }

    /// <summary>A server that shows an approved key again is listed again and says so.</summary>
    [Test]
    public async Task AServerThatIsApprovedAgain_IsOn_AndSaysItAnswers()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);
        gate.Slot.Missed(NotApproved(Seen));

        gate.Take(TestSlot.RightList);

        Assert.Multiple(() =>
        {
            Assert.That(gate.Slot.Reason, Is.Null);
            Assert.That(gate.LinesFrom(LogLevel.Information), Has.Member("The server gate answers"));
        });
    }

    /// <summary>
    /// Over real TLS, the pin of the key a server showed is in the reason and the one Warning, whether the server
    /// had a pin that didn't match or none at all.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task ARefusedKey_IsOffAndToldOnce_WithItsPin_WhetherPinnedOrNot(bool isPinned)
    {
        using X509Certificate2 shown = MadeCertificate.OnANewKey();
        using X509Certificate2 pinned = MadeCertificate.OnANewKey();
        await using MadeUpServer server = await MadeUpServer.StartAsync(certificate: shown);
        McpServerOptions gate = server.Accept();
        if (isPinned) gate.Pins = [CertificatePin.Of(pinned).Value];
        var settings = new McpServersOptions { Servers = new Dictionary<string, McpServerOptions> { ["gate"] = gate } };
        using var log = new KeptLog();
        await using var watch = new ServerWatch(settings, null, new McpServerLimits(), new TurnLimits(),
            new WaitingClock(), new Logger<ServerWatch>(log));

        await watch.StartingAsync(CancellationToken.None);

        string pin = CertificatePin.Of(shown).Value;
        IReadOnlyList<string> warnings = log.LinesFrom(LogLevel.Warning);
        Assert.Multiple(() =>
        {
            Assert.That(server.Requests, Is.Empty);
            Assert.That(watch.Slots["gate"].Reason?.IsOff, Is.True);
            Assert.That(watch.Slots["gate"].Reason?.Words, Does.Contain(pin).And.Contain(PinsKey));
            Assert.That(warnings, Has.Count.EqualTo(1));
            Assert.That(warnings[0], Does.Contain(pin).And.Contain(PinsKey));
            Assert.That(string.Join('\n', log.LinesFrom(LogLevel.Trace)), Does.Not.Contain("127.0.0.1"));
        });
    }

    /// <summary>What the check throws when a server shows the key of this pin.</summary>
    private static CertificateNotApprovedException NotApproved(string pin)
    {
        Assert.That(CertificatePin.TryParse(pin, out CertificatePin? seen), Is.True);
        return new CertificateNotApprovedException("gate", seen!, Failed);
    }
}
