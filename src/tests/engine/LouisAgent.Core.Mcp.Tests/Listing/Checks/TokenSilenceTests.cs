using LouisAgent.Core.Mcp.Connecting.Checks;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Tests.Servers;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Mcp.Tests.Listing.Checks;

/// <summary>
/// A server that was given no token, or refused the one it was given, is silent with one Warning that names the
/// server and how it ended, and never the token or an address.
/// </summary>
public class TokenSilenceTests
{
    /// <summary>The server is silent, its accepted tools stay, and the one Warning says how it ended.</summary>
    [TestCase(401, "invalid_token")]
    [TestCase(403, "insufficient_scope")]
    public async Task ARefusedToken_IsASilence_WithOneWarning_OfTheStatusAndTheErrorCode(int status, string error)
    {
        await using var gate = new TestSlot(TestSlot.RightHash);
        gate.Take(TestSlot.RightList);

        gate.Slot.Missed(new TokenRefusedException("gate", status, error));
        gate.Slot.Missed(new TokenRefusedException("gate", status, error));

        IReadOnlyList<string> warnings = gate.LinesFrom(LogLevel.Warning);
        Assert.Multiple(() =>
        {
            Assert.That(gate.Slot.Reason?.IsOff, Is.False);
            Assert.That(gate.Tools, Is.Not.Empty);
            Assert.That(warnings, Has.Count.EqualTo(1));
            Assert.That(warnings[0],
                Does.Contain("gate").And.Contain($"{status}").And.Contain(error).And.Not.Contain(TestSlot.Host));
        });
    }

    /// <summary>A token that was never given is told with its reason, once.</summary>
    [Test]
    public async Task ATokenNotGiven_IsASilence_WithOneWarning_OfItsReason()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);

        gate.Slot.Missed(new TokenNotGivenException("gate", McpCredentialsErrorMessage.TokenSourceGaveNone));
        gate.Slot.Missed(new TokenNotGivenException("gate", McpCredentialsErrorMessage.TokenSourceGaveNone));

        IReadOnlyList<string> warnings = gate.LinesFrom(LogLevel.Warning);
        Assert.Multiple(() =>
        {
            Assert.That(gate.Slot.Reason?.IsOff, Is.True, "no list ever came");
            Assert.That(warnings, Has.Count.EqualTo(1));
            Assert.That(warnings[0], Does.Contain("gate").And.Contain("gave none"));
        });
    }

    /// <summary>Another ending is told again, and the server's return is told as it always is.</summary>
    [Test]
    public async Task AnotherEnding_IsToldAgain_AndTheReturnIsToldOnce()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);

        gate.Slot.Missed(new TokenRefusedException("gate", 401, "invalid_token"));
        gate.Slot.Missed(new TokenRefusedException("gate", 403, "insufficient_scope"));
        gate.Take(TestSlot.RightList);

        Assert.Multiple(() =>
        {
            Assert.That(gate.LinesFrom(LogLevel.Warning), Has.Count.EqualTo(2));
            Assert.That(gate.LinesFrom(LogLevel.Information), Has.One.EqualTo("The server gate answers"));
        });
    }

    /// <summary>
    /// A silence for any other reason says what it always did, and keeps the failure for a developer.
    /// </summary>
    [Test]
    public async Task AnyOtherSilence_IsToldAsItWas()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);

        gate.Miss();

        Assert.Multiple(() =>
        {
            Assert.That(gate.LinesFrom(LogLevel.Warning),
                Is.EqualTo(new[] { "The server gate doesn't answer, and is asked again by itself" }));
            Assert.That(gate.LinesFrom(LogLevel.Debug), Has.Some.Contain(TestSlot.Host));
        });
    }
}
