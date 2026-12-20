using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Core.Mcp.Connecting.Checks;
using LouisAgent.Core.Mcp.Credentials;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Failures;
using LouisAgent.Core.Mcp.Tools;

namespace LouisAgent.Core.Mcp.Tests.Connecting.Checks;

/// <summary>
/// A call or a read that a check stopped before anything left is told as one that didn't run, in the words the model
/// already reads for that, and the log gets the check's own words: the pin seen or why no token was given, and no
/// address.
/// </summary>
public class StoppedByACheckTests
{
    /// <summary>The pin of the key the server showed.</summary>
    private const string Seen = "9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08";

    /// <summary>.NET's own failure, which holds the server's address.</summary>
    private static readonly HttpRequestException Refused =
        new(HttpRequestError.SecureConnectionError, "The SSL connection could not be established (127.0.0.1:8443)");

    /// <summary>A call stopped because the server's certificate wasn't trusted didn't run.</summary>
    [Test]
    public void ACall_StoppedForItsCertificate_DidNotRun() =>
        AssertNotRun(ServerToolFailure.Of(NotApproved(), "gate_turn"), "gate_turn");

    /// <summary>A read stopped because the server's certificate wasn't trusted read nothing.</summary>
    [Test]
    public void ARead_StoppedForItsCertificate_DidNotRun() =>
        AssertNotRun(ServerToolFailure.OfRead(NotApproved(), "gate_read_link", "gate"), "gate_read_link");

    /// <summary>
    /// The log of a read gets the check's words, with the pin to copy and the setting to write it in.
    /// </summary>
    [Test]
    public void TheLogOfARead_HasThePinAndTheSetting_AndNoAddress() =>
        Assert.That(ServerToolFailure.OfReadForLog(NotApproved()),
            Does.Contain(Seen).And.Contain("McpServers:Servers:gate:Pins").And.Not.Contain("127.0.0.1"));

    /// <summary>A call stopped because there was no token to carry didn't run.</summary>
    [Test]
    public void ACall_StoppedForWantOfAToken_DidNotRun() =>
        AssertNotRun(ServerToolFailure.Of(NotGiven(), "gate_turn"), "gate_turn");

    /// <summary>A read stopped because there was no token to carry read nothing.</summary>
    [Test]
    public void ARead_StoppedForWantOfAToken_DidNotRun() =>
        AssertNotRun(ServerToolFailure.OfRead(NotGiven(), "gate_read_link", "gate"), "gate_read_link");

    /// <summary>The log of a read gets the check's words, which say why no token was given.</summary>
    [Test]
    public void TheLogOfARead_SaysWhyNoTokenWasGiven() =>
        Assert.That(ServerToolFailure.OfReadForLog(NotGiven()),
            Does.Contain(MessageText.Format(McpCredentialsErrorMessage.TokenSourceGaveNone)));

    /// <summary>The failure of a server whose key wasn't approved.</summary>
    private static CertificateNotApprovedException NotApproved() => new("gate", CertificatePin.Parse(Seen), Refused);

    /// <summary>The failure of a request the product gave no token for.</summary>
    private static TokenNotGivenException NotGiven() => new("gate", McpCredentialsErrorMessage.TokenSourceGaveNone);

    /// <summary>It was told in the words the model reads for a tool that didn't run, and the audit knows.</summary>
    private static void AssertNotRun(Exception told, string tool)
    {
        var notRun = new ToolNotRunHoles(tool);
        Assert.Multiple(() =>
        {
            Assert.That(told, Is.TypeOf<EffectNotAppliedException>());
            Assert.That(told.Message, Is.EqualTo(MessageText.Format(McpServersToolMessage.ToolNotRun, notRun)));
        });
    }
}
