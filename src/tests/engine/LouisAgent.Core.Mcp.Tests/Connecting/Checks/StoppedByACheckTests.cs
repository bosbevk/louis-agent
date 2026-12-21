using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Core.Mcp.Connecting.Checks;
using LouisAgent.Core.Mcp.Credentials;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Failures;
using LouisAgent.Core.Mcp.Tools;
using Microsoft.AspNetCore.Http;

namespace LouisAgent.Core.Mcp.Tests.Connecting.Checks;

/// <summary>
/// A call or a read that a check stopped before anything left, or whose token the server refused, is told as one that
/// didn't run, in the words the model already reads for that. The log gets the check's own words: the pin seen, why no
/// token was given or how it was refused, and no address.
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

    /// <summary>A read whose token the server refused read nothing.</summary>
    [Test]
    public void ARead_WhoseTokenWasRefused_DidNotRun() =>
        AssertNotRun(ServerToolFailure.OfRead(Refusal(), "gate_read_link", "gate"), "gate_read_link");

    /// <summary>The log of a read gets the refusal's words: the status and the server's error code.</summary>
    [Test]
    public void TheLogOfARead_SaysTheTokenWasRefused_AndHow() =>
        Assert.That(ServerToolFailure.OfReadForLog(Refusal()), Is.EqualTo(Refusal().Message)
            .And.Contain("403").And.Contain("insufficient_scope"));

    /// <summary>The failure of a server whose key wasn't approved.</summary>
    private static CertificateNotApprovedException NotApproved()
    {
        Assert.That(CertificatePin.TryParse(Seen, out CertificatePin? seen), Is.True);
        return new CertificateNotApprovedException("gate", seen!, Refused);
    }

    /// <summary>The failure of a request the product gave no token for.</summary>
    private static TokenNotGivenException NotGiven() => new("gate", McpCredentialsErrorMessage.TokenSourceGaveNone);

    /// <summary>The failure of a request whose token the server refused, for want of a scope.</summary>
    private static TokenRefusedException Refusal() => new("gate", StatusCodes.Status403Forbidden, "insufficient_scope");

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
